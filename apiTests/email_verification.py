"""Run against the local Konaki Compose stack from the repository root."""

import argparse
import concurrent.futures
import json
import os
import re
import subprocess
import time
import urllib.error
import urllib.parse
import urllib.request
import uuid
from contextlib import contextmanager

API = os.getenv("KONAKI_TEST_API", "http://127.0.0.1:8080")
FRONTEND = os.getenv("KONAKI_TEST_FRONTEND", "http://127.0.0.1:3000")
MAILPIT = os.getenv("KONAKI_TEST_MAILPIT", "http://127.0.0.1:8025")
GENERIC = "If an eligible account exists, a verification email will be sent."


def request(base, path, payload=None, expected=200):
    data = None if payload is None else json.dumps(payload).encode()
    headers = {} if data is None else {"Content-Type": "application/json"}
    req = urllib.request.Request(base + path, data=data, headers=headers)
    try:
        response = urllib.request.urlopen(req, timeout=25)
    except urllib.error.HTTPError as error:
        response = error
    with response:
        assert response.code == expected, f"{path.split('?')[0]}: expected {expected}, got {response.code}"
        body = response.read()
        if body and "json" in response.headers.get("Content-Type", ""):
            return json.loads(body)
        return body


def register(base=API, sent=True):
    email = new_email()
    response = register_email(email, base, sent)
    return response["userId"], email


def register_email(email, base=API, sent=True):
    response = request(base, "/api/auth/register", registration(email), expected=201)
    assert response["status"] == "PendingVerification"
    assert response["emailVerificationRequired"] is True
    assert response["emailVerificationSent"] is sent
    assert {"token", "verificationToken", "verificationUrl"}.isdisjoint(response)
    return response


def new_email():
    return f"verification-test-{uuid.uuid4().hex}@example.com"


def registration(email):
    return {"firstName": "Konaki <Test>", "lastName": "Verification",
            "email": email, "password": f"Konaki!{uuid.uuid4().hex}"}


def messages(email):
    listing = request(MAILPIT, "/api/v1/messages")
    return [mail for mail in listing["messages"]
            if mail["Subject"] == "Verify your Konaki email address"
            and any(recipient["Address"] == email for recipient in mail["To"])]


def mail_link(email, excluding=None):
    for _ in range(30):
        matching = [mail for mail in messages(email) if mail["ID"] != excluding]
        if matching:
            identifier = matching[0]["ID"]
            message = request(MAILPIT, "/api/v1/message/" + identifier)
            assert message["From"]["Address"] == "noreply@konaki.test"
            assert "Konaki &lt;Test&gt;" in message["HTML"]
            assert "Verify Email Address" in message["HTML"]
            assert "Konaki <Test>" in message["Text"]
            link = re.search(r"https?://[^\s]+/verify-email\?[^\s]+", message["Text"])
            assert link, "No verification URL in the plain-text email"
            return identifier, link.group()
        time.sleep(0.25)
    raise AssertionError("Expected a verification email in Mailpit")


def verification_payload(link):
    parameters = urllib.parse.parse_qs(urllib.parse.urlsplit(link).query)
    return {name: parameters[name][0] for name in ("userId", "token")}


def database(sql):
    return subprocess.check_output(
        ["docker", "compose", "exec", "-T", "konaki-db", "sh", "-c",
         'exec psql -XAt -v ON_ERROR_STOP=1 -U "$POSTGRES_USER" -d "$POSTGRES_DB"',
        ], input=sql, text=True,
    ).strip()


def account_state(identifier):
    identifier = uuid.UUID(identifier)
    return database(
        f"""SELECT "EmailConfirmed"::text || ':' || "Status"
            FROM identity.users WHERE "Id" = '{identifier}';"""
    )


def set_blocked_state(identifier, status):
    assert status in ("Suspended", "Disabled")
    identifier = uuid.UUID(identifier)
    assert database(
        f"""UPDATE identity.users SET "Status" = '{status}', "ConcurrencyStamp" = '{uuid.uuid4()}'
            WHERE "Id" = '{identifier}' RETURNING "Status";"""
    ).splitlines()[0] == status


def verify(payload, base=API, expected=200):
    return request(base, "/api/auth/verify-email", payload, expected)


def resend(email, expected=200, base=API):
    return request(base, "/api/auth/resend-verification", {"email": email}, expected)


def wait_api(base):
    for _ in range(90):
        try:
            if request(base, "/openapi/v1.json"):
                return
        except (AssertionError, OSError):
            time.sleep(1)
    raise AssertionError("API did not become ready")


@contextmanager
def isolated_api(*environment):
    name = "konaki-verification-test-" + uuid.uuid4().hex[:10]
    command = ["docker", "compose", "run", "--rm", "-d", "--no-deps", "--name", name,
               "-p", "127.0.0.1::8080"]
    for variable in environment:
        command.extend(("-e", variable))
    command.extend(("konaki-api", "dotnet", "/app/src/Konaki.Api/bin/Debug/net10.0/Konaki.Api.dll"))
    subprocess.run(command, check=True, stdout=subprocess.DEVNULL)
    try:
        address = subprocess.check_output(["docker", "port", name, "8080/tcp"], text=True).strip()
        base = "http://" + address
        wait_api(base)
        yield base
    finally:
        subprocess.run(["docker", "stop", name], check=True, stdout=subprocess.DEVNULL)


def test_main_flow():
    identifier, email = register()
    assert account_state(identifier) == "false:PendingVerification"
    original, link = mail_link(email)
    valid_request = verification_payload(link)
    assert valid_request["userId"] == identifier

    generic_error = verify(dict(valid_request, token="%%%"), expected=400)
    assert verify(dict(valid_request, token="YWJj"), expected=400) == generic_error
    assert verify(dict(valid_request, userId=str(uuid.uuid4())), expected=400) == generic_error
    verify(dict(valid_request, userId="not-a-uuid"), expected=400)
    assert account_state(identifier) == "false:PendingVerification"

    assert resend(email)["message"] == GENERIC
    _, resend_link = mail_link(email, excluding=original)
    assert verification_payload(resend_link)["userId"] == identifier
    resend(email.upper(), expected=429)
    unknown = new_email()
    assert resend(unknown)["message"] == GENERIC
    resend(unknown, expected=429)
    assert not messages(unknown)

    with concurrent.futures.ThreadPoolExecutor(max_workers=4) as pool:
        results = list(pool.map(verify, [valid_request] * 4))
    assert all(value["emailConfirmed"] and value["status"] == "Active" for value in results)
    assert account_state(identifier) == "true:Active"
    assert verify(verification_payload(resend_link)) == results[0]
    print("PASS registration, Mailpit HTML and text, invalid links, resend, cooldown, concurrency, and valid replay")

    identifier, verified_email = register()
    _, link = mail_link(verified_email)
    verify(verification_payload(link))
    before = len(messages(verified_email))
    assert resend(verified_email)["message"] == GENERIC
    assert len(messages(verified_email)) == before
    print("PASS verified-account resend is generic and sends no mail")

    for status in ("Suspended", "Disabled"):
        identifier, blocked_email = register()
        _, link = mail_link(blocked_email)
        set_blocked_state(identifier, status)
        assert verify(verification_payload(link), expected=400) == generic_error
        assert resend(blocked_email)["message"] == GENERIC
        assert len(messages(blocked_email)) == 1
        assert account_state(identifier) == f"false:{status}"
    print("PASS suspended and disabled accounts cannot verify or receive resend mail")


def test_isolated_settings():
    with isolated_api("Identity__EmailVerificationExpiryHours=0.001") as short_lived:
        identifier, email = register(short_lived)
        _, link = mail_link(email)
        time.sleep(4.5)
        verify(verification_payload(link), short_lived, expected=400)
        assert account_state(identifier) == "false:PendingVerification"
        for _ in range(20):
            assert resend(new_email(), base=short_lived)["message"] == GENERIC
        resend(new_email(), expected=429, base=short_lived)
    print("PASS token expires with an isolated short lifespan and resend is limited by IP")

    with isolated_api("Email__SmtpPort=1") as smtp_unavailable:
        identifier, email = register(smtp_unavailable, sent=False)
        assert account_state(identifier) == "false:PendingVerification"
        assert not messages(email)
    assert resend(email)["message"] == GENERIC
    _, link = mail_link(email)
    verify(verification_payload(link))
    assert account_state(identifier) == "true:Active"
    print("PASS SMTP failure preserves account and resend recovers it")


def test_recreation():
    identifier, email = register()
    _, link = mail_link(email)
    previous = subprocess.check_output(["docker", "compose", "ps", "-q", "konaki-api"], text=True).strip()
    subprocess.run(["docker", "compose", "up", "-d", "--no-deps", "--force-recreate", "konaki-api"], check=True)
    wait_api(API)
    current = subprocess.check_output(["docker", "compose", "ps", "-q", "konaki-api"], text=True).strip()
    assert current and previous != current
    verify(verification_payload(link))
    assert account_state(identifier) == "true:Active"
    print("PASS pre-existing verification token survives API container recreation")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--isolated-settings", action="store_true", help="start short-lived API containers")
    parser.add_argument("--recreate-api", action="store_true", help="recreate the development API only")
    options = parser.parse_args()
    wait_api(API)
    definition = request(API, "/openapi/v1.json")
    assert all(f"/api/auth/{route}" in definition["paths"]
               for route in ("register", "verify-email", "resend-verification"))
    test_main_flow()
    if options.isolated_settings:
        test_isolated_settings()
    if options.recreate_api:
        test_recreation()
