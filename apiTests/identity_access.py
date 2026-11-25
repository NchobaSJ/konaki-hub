"""Identity contract integration tests for the local development stack."""

import argparse
import base64
import concurrent.futures
import hashlib
import hmac
import json
import secrets
import urllib.error
import urllib.parse
import urllib.request
import time
from pathlib import Path
from http.cookiejar import CookieJar

from email_verification import API, FRONTEND, MAILPIT, account_state, database, isolated_api, mail_link, new_email, request, set_blocked_state, verification_payload


def call(path, *, method="GET", data=None, token=None, status=200, base=API, opener=None, origin=None):
    headers = {"Content-Type": "application/json"} if data is not None else {}
    if token:
        headers["Authorization"] = "Bearer " + token
    if origin:
        headers.update({"Origin": origin, "X-Konaki-Action": "1"})
    req = urllib.request.Request(base + path, method=method, headers=headers,
                                 data=json.dumps(data).encode() if data is not None else None)
    try:
        response = (opener.open if opener else urllib.request.urlopen)(req, timeout=35)
    except urllib.error.HTTPError as error:
        response = error
    with response:
        allowed = status if isinstance(status, tuple) else (status,)
        assert response.code in allowed, f"{method} {path}: expected {status}, got {response.code}"
        body = response.read()
        if isinstance(status, tuple):
            return response.code
        return json.loads(body) if body and "json" in response.headers.get("Content-Type", "") else body


def password():
    return "Konaki!" + secrets.token_hex(16)


def new_account(confirmed=True, base=API):
    email, secret = new_email(), password()
    result = call("/api/auth/register", method="POST",
                  data={"firstName": "Konaki <Test>", "lastName": "Access", "email": email, "password": secret}, status=201, base=base)
    if confirmed:
        _, link = mail_link(email)
        call("/api/auth/verify-email", method="POST", data=verification_payload(link), base=base)
    return result["userId"], email, secret


def login(email, secret, status=200, base=API):
    return call("/api/auth/login", method="POST", data={"email": email, "password": secret}, status=status, base=base)


def refresh(pair, status=200):
    return call("/api/auth/refresh", method="POST", data={"refreshToken": pair["refreshToken"]}, status=status)


def reset_message(email):
    listing = request(MAILPIT, "/api/v1/messages")
    item = next(mail for mail in listing["messages"] if mail["Subject"] == "Reset your Konaki password"
                and any(address["Address"] == email for address in mail["To"]))
    content = request(MAILPIT, "/api/v1/message/" + item["ID"])
    link = next(line for line in content["Text"].splitlines() if "/reset-password?" in line)
    params = urllib.parse.parse_qs(urllib.parse.urlsplit(link).query)
    return {name: params[name][0] for name in ("userId", "token")}


def jwt_claims(token):
    middle = token.split(".")[1]
    return json.loads(base64.urlsafe_b64decode(middle + "=" * (-len(middle) % 4)))


def assert_jwt_rejections(token):
    line = next(line for line in Path(".env").read_text().splitlines() if line.startswith("JWT_SIGNING_KEY="))
    key = base64.b64decode(line.split("=", 1)[1].strip().strip('"'))
    header = token.split(".")[0]
    claims = jwt_claims(token)
    for changes in ({"exp": int(time.time()) - 60, "nbf": int(time.time()) - 120},
                    {"iss": "Invalid issuer"}, {"aud": "Incorrect audience"}, {"sid": None}):
        payload = base64.urlsafe_b64encode(json.dumps(claims | changes).encode()).rstrip(b"=").decode()
        unsigned = f"{header}.{payload}"
        signature = base64.urlsafe_b64encode(hmac.new(key, unsigned.encode(), hashlib.sha256).digest()).rstrip(b"=").decode()
        call("/api/auth/me", token=f"{unsigned}.{signature}", status=401)
    call("/api/auth/me", token="malformed", status=401)


def main():
    owner, email, secret = new_account()
    unknown = new_email()
    assert login(email, "incorrect", 401) == login(unknown, "incorrect", 401)
    pair = login(email, secret)
    access = pair["accessToken"]
    assert call("/api/auth/me", token=access)["roles"] == ["User"]
    call("/api/auth/me", status=401)
    call("/api/auth/me", token=access + "x", status=401)
    assert_jwt_rejections(access)
    profile = call("/api/auth/me", method="PATCH", token=access,
                   data={"firstName": "Updated", "lastName": "Test", "phoneNumber": "+26650000000"})
    assert profile["firstName"] == "Updated" and profile["phoneNumber"] == "+26650000000"
    words = {"passwordHash", "securityStamp", "concurrencyStamp", "refreshToken", "tokenHash"}
    assert words.isdisjoint(profile)
    call("/api/auth/me", method="PATCH", token=access,
         data={"firstName": "Updated", "lastName": "Test", "status": "Active", "roles": ["SuperAdmin"]}, status=400)
    workspace = call("/api/me/workspaces", token=access)
    assert [entry["id"] for entry in workspace["workspaces"]] == ["personal"]
    for identifier in ("bad", "provider", "career", "organisation", "administration"):
        call("/api/me/workspaces/switch", method="POST", token=access, data={"workspaceId": identifier}, status=404)
    call("/api/me/workspaces/switch", method="POST", token=access, data={"workspaceId": "personal"})
    call("/api/admin/users", token=access, status=403)
    print("PASS login, default role, authenticated profile, mass-assignment rejection and workspace access")

    other, other_email, other_password = new_account()
    other_pair = login(other_email, other_password)
    target = call("/api/auth/sessions", token=other_pair["accessToken"])[0]["id"]
    call("/api/auth/sessions/" + target, method="DELETE", token=access, status=404)
    call("/api/admin/users/" + other + "/roles", method="POST", token=access,
         data={"roleId": "8eed5e06-97a2-43ec-a158-ae4ac9f56e02"}, status=403)
    refresh({"refreshToken": "A" * 43}, 401)
    updated = refresh(pair)
    assert updated["refreshToken"] != pair["refreshToken"]
    refresh(pair, 401)
    refresh(updated, 401)
    call("/api/auth/me", token=updated["accessToken"], status=401)
    concurrent_pair = login(email, secret)
    def rotate_once():
        try:
            return refresh(concurrent_pair)
        except AssertionError as error:
            assert "got 401" in str(error)
            return None
    with concurrent.futures.ThreadPoolExecutor(max_workers=2) as pool:
        outcomes = list(pool.map(lambda _: rotate_once(), range(2)))
    assert sum(outcome is not None for outcome in outcomes) == 1
    reply = next(outcome for outcome in outcomes if outcome)
    call("/api/auth/me", token=reply["accessToken"], status=401)
    pair, second = login(email, secret), login(email, secret)
    call("/api/auth/logout", method="POST", token=pair["accessToken"], status=204)
    refresh(pair, 401)
    call("/api/auth/me", token=second["accessToken"])
    call("/api/auth/logout-all", method="POST", token=second["accessToken"], status=204)
    call("/api/auth/me", token=second["accessToken"], status=401)
    expired_credential = login(email, secret)
    digest = hashlib.sha256(expired_credential["refreshToken"].encode()).hexdigest().upper()
    database(f"""UPDATE identity.refresh_tokens SET "ExpiresAt" = now() - interval '1 second' WHERE "TokenHash" = '{digest}';""")
    refresh(expired_credential, 401)
    expired_session = login(email, secret)
    session_id = jwt_claims(expired_session["accessToken"])["sid"]
    database(f"""UPDATE identity.refresh_sessions SET "ExpiresAt" = now() - interval '1 second' WHERE "Id" = '{session_id}';""")
    refresh(expired_session, 401)
    call("/api/auth/me", token=expired_session["accessToken"], status=401)
    print("PASS rotation, replay detection, concurrent rotation, ownership and logout")

    pair = login(email, secret)
    replacement = password()
    call("/api/auth/change-password", method="POST", token=pair["accessToken"],
         data={"currentPassword": secret, "newPassword": replacement}, status=204)
    refresh(pair, 401)
    login(email, secret, 401)
    pair = login(email, replacement)
    forgot = call("/api/auth/forgot-password", method="POST", data={"email": email})
    assert forgot == call("/api/auth/forgot-password", method="POST", data={"email": unknown})
    reset = reset_message(email)
    assert reset["userId"] == owner
    call("/api/auth/reset-password", method="POST", data=dict(reset, token="invalid", newPassword=password()), status=400)
    newest = password()
    call("/api/auth/reset-password", method="POST", data=dict(reset, newPassword=newest), status=204)
    call("/api/auth/reset-password", method="POST", data=dict(reset, newPassword=password()), status=400)
    refresh(pair, 401)
    login(email, replacement, 401)
    login(email, newest)
    assert account_state(owner) == "true:Active"
    unverified, pending_email, pending_pass = new_account(False)
    assert login(pending_email, pending_pass, 403)["code"] == "verification_required"
    for _ in range(5):
        login(pending_email, "incorrect", 401)
    assert login(pending_email, pending_pass, 403)["code"] == "account_locked"
    assert account_state(unverified) == "false:PendingVerification"
    for state in ("Suspended", "Disabled"):
        account, address, passphrase = new_account()
        banned = login(address, passphrase)
        set_blocked_state(account, state)
        call("/api/auth/me", token=banned["accessToken"], status=401)
        refresh(banned, 401)
        assert login(address, passphrase, 403)["code"] == "account_unavailable"
    print("PASS password change, reset mail, reset replay, lockout, blocked account and session enforcement")

    jar = CookieJar()
    opener = urllib.request.build_opener(urllib.request.HTTPCookieProcessor(jar))
    signin = {"email": email, "password": newest}
    call("/api/auth/login", method="POST", data=signin, base=FRONTEND, opener=opener, status=403)
    call("/api/auth/login", method="POST", data=signin, base=FRONTEND, opener=opener, origin="https://other.example", status=403)
    assert call("/api/auth/login", method="POST", data=signin, base=FRONTEND, opener=opener, origin=FRONTEND, status=204) == b""
    assert len(list(jar)) == 2 and all(cookie.has_nonstandard_attr("HttpOnly") and cookie.path == "/" for cookie in jar)
    assert call("/api/auth/me", base=FRONTEND, opener=opener)["id"] == owner
    call("/api/auth/refresh", method="POST", base=FRONTEND, opener=opener, origin=FRONTEND, status=204)
    call("/api/auth/logout", method="POST", base=FRONTEND, opener=opener, origin=FRONTEND, status=204)
    assert not list(jar)
    print("PASS BFF origin and CSRF checks, HttpOnly cookies, refresh, and cookie clearing")

    for _ in range(31):
        if call("/api/auth/login", method="POST", data={}, status=(400, 429)) == 429:
            break
    else:
        raise AssertionError("Login rate limit did not apply")
    print("PASS login request limit")


def expired_password_reset():
    with isolated_api("Identity__PasswordResetMinutes=1") as short_lived:
        identifier, email, secret = new_account(base=short_lived)
        call("/api/auth/forgot-password", method="POST", data={"email": email}, base=short_lived)
        reset = reset_message(email)
        assert reset["userId"] == identifier
        time.sleep(62)
        reply = call("/api/auth/reset-password", method="POST", data=dict(reset, newPassword=password()),
                     base=short_lived, status=400)
        assert any(error["code"] == "InvalidToken" for error in reply["errors"])
        login(email, secret, base=short_lived)
    print("PASS expired password reset token leaves the existing password valid")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--password-expiry", action="store_true", help="also test a one-minute reset token in a temporary API")
    args = parser.parse_args()
    main()
    if args.password_expiry:
        expired_password_reset()
