"""End-to-end marketplace checks with disposable PostgreSQL and API containers."""

from concurrent.futures import ThreadPoolExecutor
from datetime import datetime, timedelta, timezone
import json
import struct
import subprocess
import time
import urllib.error
import urllib.request
import zlib
import uuid

from identity_access import call, login, new_account
from email_verification import MAILPIT, request
from identity_administration import isolated_stack, API_DLL


def photo_png(width=2, height=2):
    def chunk(kind, body):
        return struct.pack(">I", len(body)) + kind + body + struct.pack(">I", zlib.crc32(kind + body))
    header = struct.pack(">2I5B", width, height, 8, 2, 0, 0, 0)
    rows = (b"\x00" + b"\x10\x20\x30" * 2) * 2
    return (b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", header)
            + chunk(b"tEXt", b"Comment\x00PRIVATE-METADATA")
            + chunk(b"IDAT", zlib.compress(rows)) + chunk(b"IEND", b""))


def upload_photo(base, path, access, *, status=201, media=None, purpose=None, content_type="image/png", field="purpose"):
    boundary = str(uuid.uuid4())
    fields = (f'--{boundary}\r\nContent-Disposition: form-data; name="{field}"\r\n\r\n'
              f'{purpose}\r\n').encode() if purpose else b''
    file_part = (f'--{boundary}\r\nContent-Disposition: form-data; name="file"; filename="example.png"\r\n'
                 f'Content-Type: {content_type}\r\n\r\n').encode()
    payload = fields + file_part + (photo_png() if media is None else media) + f"\r\n--{boundary}--\r\n".encode()
    request = urllib.request.Request(base + "/api/marketplace/" + path, method="POST", data=payload,
        headers={"Authorization": f"Bearer {access}", "Content-Type": f"multipart/form-data; boundary={boundary}"})
    try:
        response = urllib.request.urlopen(request, timeout=40)
    except urllib.error.HTTPError as error:
        response = error
    with response:
        assert response.status == status, f"{path}: expected {status}, got {response.status}"
        return json.loads(response.read()) if status == 201 else None


def main(base, container):
    _, reviewer_mail, reviewer_password = new_account(base=base)
    bootstrap = subprocess.run(
        ["docker", "exec", "-i", "-e", f"KONAKI_BOOTSTRAP_EMAIL={reviewer_mail}",
         container, "dotnet", API_DLL, "bootstrap-admin"],
        input=reviewer_password + "\n", text=True, stdout=subprocess.DEVNULL,
        stderr=subprocess.DEVNULL,
    )
    assert bootstrap.returncode == 0
    owner_id, owner_mail, owner_password = new_account(base=base)
    customer_id, customer_mail, customer_password = new_account(base=base)
    reviewer = login(reviewer_mail, reviewer_password, base=base)["accessToken"]
    owner = login(owner_mail, owner_password, base=base)["accessToken"]
    customer = login(customer_mail, customer_password, base=base)["accessToken"]

    def api(path, method="GET", data=None, token=None, status=200):
        return call("/api/marketplace/" + path, method=method, data=data, token=token, status=status, base=base)

    catalogue = {row["key"]: row["label"] for row in api("categories")}
    assert len(catalogue) == 13
    assert [catalogue[key] for key in ("food", "building", "education")] == ["Food", "Building and Renovation", "Tutoring and Education"]
    payload = {
        "type": "Business", "name": "Example Electrical", "headline": "Home electrical work",
        "description": "Lighting and fault finding.", "district": "Maseru", "category": "home",
        "serviceAreas": ["Berea"], "businessPhone": "+26650000000", "businessEmail": "contact@example.com",
    }
    assert api("providers/mine", token=owner) is None
    for required in ("businessPhone", "businessEmail"):
        api("providers", "POST", {key: value for key, value in payload.items() if key != required}, owner, 400)
    api("providers", "POST", payload | {"businessEmail": "invalid"}, owner, 400)
    call("/api/me/workspaces/switch", method="POST", data={"workspaceId": "provider"}, token=owner, status=404, base=base)
    profile = api("providers", "POST", payload, owner, 201)
    for workspace in ("provider", "personal"):
        selected = call("/api/me/workspaces/switch", method="POST", data={"workspaceId": workspace}, token=owner, base=base)
        assert selected["currentWorkspace"]["id"] == workspace
        assert {choice["id"] for choice in selected["workspaces"]} == {"provider", "personal"}
        assert call("/api/me/workspaces", token=owner, base=base)["currentWorkspace"]["id"] == workspace
    call("/api/me/workspaces/switch", method="POST", data={"workspaceId": "provider"}, token=customer, status=404, base=base)
    profile_id, slug = profile["id"], profile["slug"]
    assert "ownerId" not in profile and owner_id != profile_id
    api(f"providers/{slug}", status=404)
    database_name = container.replace("-api-", "-db-")
    subprocess.run(["docker", "exec", "-i", database_name, "psql", "-X", "-v", "ON_ERROR_STOP=1",
                    "-U", "postgres", "-d", "konaki"], check=True, text=True, stdout=subprocess.DEVNULL,
                   input=f"""UPDATE marketplace.providers SET "BusinessEmail" = NULL WHERE "Id" = '{uuid.UUID(profile_id)}';""")
    failure = api(f"providers/{profile_id}/submit", "POST", token=owner, status=400)
    assert "business email" in failure["message"]
    assert api("providers/mine", token=owner)["status"] == "Draft"
    api(f"providers/{profile_id}", "PATCH", payload, owner)
    api(f"providers/{profile_id}/submit", "POST", token=owner, status=204)
    api(f"providers/{profile_id}/publish", "POST", token=owner, status=403)
    assert api("providers/review-queue", token=reviewer)[0]["id"] == profile_id
    assert any(item["id"] == profile_id for item in api("providers/reviews?page=1", token=reviewer)["items"])
    assert not api("providers/reviews?page=1&search=NoMatchingReview987", token=reviewer)["items"]
    assert api(f"providers/{profile_id}/review", token=reviewer)["description"] == payload["description"]
    api(f"providers/{profile_id}/review", token=owner, status=403)
    api(f"providers/{profile_id}/publish", "POST", token=reviewer, status=204)
    public_contact = api(f"providers/{slug}")
    assert public_contact["businessPhone"] == payload["businessPhone"] and public_contact["businessEmail"] == payload["businessEmail"]
    assert owner_mail != public_contact["businessEmail"] and owner_mail not in str(public_contact)
    assert not public_contact["supportsWhatsApp"] and public_contact["facebookUrl"] is None
    for bad_url in ("http://facebook.com/example", "https://facebook.com.evil.example/example", "https://evil.example@facebook.com/example"):
        api(f"providers/{profile_id}", "PATCH", payload | {"facebookUrl": bad_url}, owner, 400)
    api(f"providers/{profile_id}", "PATCH", payload | {
        "supportsWhatsApp": True, "facebookUrl": "https://www.facebook.com/example",
    }, owner)
    channels = api(f"providers/{slug}")
    assert channels["supportsWhatsApp"] and channels["facebookUrl"] == "https://www.facebook.com/example"
    api(f"providers/{profile_id}", "PATCH", payload | {"publishPhone": False}, owner)
    hidden = api(f"providers/{slug}")
    assert hidden["businessPhone"] is None and not hidden["supportsWhatsApp"]
    api(f"providers/{profile_id}", "PATCH", payload | {"publishPhone": True}, owner)

    api(f"providers/{profile_id}", "PATCH", payload | {"supportsWhatsApp": False, "facebookUrl": ""}, owner)
    channels = api(f"providers/{slug}")
    assert not channels["supportsWhatsApp"] and channels["facebookUrl"] is None

    assert api("providers?district=Berea")[0]["id"] == profile_id
    revised = payload | {"district": "Leribe", "serviceAreas": ["Berea", "Maseru", "Leribe"],
                        "businessEmail": "updated@example.com", "businessPhone": "+26650000001"}
    api(f"providers/{profile_id}", "PATCH", revised, customer, 404)
    switched = api(f"providers/{profile_id}", "PATCH", revised | {"category": "automotive"}, owner)
    assert switched["category"] == "automotive"
    api(f"providers/{profile_id}", "PATCH", revised, owner)
    updated = api(f"providers/{slug}")
    assert updated["district"] == "Leribe" and updated["serviceAreas"] == ["Berea", "Maseru"]
    assert updated["businessEmail"] == revised["businessEmail"] and updated["businessPhone"] == revised["businessPhone"]
    api(f"providers/{profile_id}", "PATCH", payload, owner)
    print("PASS required public business contacts, live coverage edits and customer/provider workspace switching")

    admin_path = f"/api/admin/providers/{profile_id}"
    billing_path = f"billing/providers/{profile_id}"
    call(admin_path, token=owner, status=403, base=base)
    call(admin_path + "/complimentary", method="POST", data={"plan": "Pro", "days": 30}, token=customer, status=403, base=base)
    directory = call("/api/admin/providers?search=Example", token=reviewer, base=base)
    assert directory["items"][0]["businessPhone"] == payload["businessPhone"]
    for plan in ("Pro", "Basic"):
        grant = {"plan": plan, "days": 30}
        call(admin_path + "/complimentary", method="POST", data=grant, token=reviewer, status=204, base=base)
        details = call(admin_path, token=reviewer, base=base)
        term = details["active"]
        assert term["plan"] == plan and term["complimentary"] and term["grantedBy"]
        assert term["categoryLimit"] == (3 if plan == "Basic" else None)
        assert not details["invoices"] and details["profile"]["businessEmail"] == payload["businessEmail"]
        assert api(billing_path, token=owner)["active"]["id"] == term["id"]
        api(f"providers/{profile_id}/analytics", token=owner)
        api(billing_path + "/checkout", "POST", {"plan": "Pro", "key": str(uuid.uuid4()), "method": "MPesa"}, owner, 409)
        call(admin_path + "/complimentary", method="POST", data=grant, token=reviewer, status=409, base=base)
        revoke = admin_path + f"/complimentary/{term['id']}/revoke"
        call(revoke, method="POST", token=owner, status=403, base=base)
        call(revoke, method="POST", token=reviewer, status=204, base=base)
        expired = api(billing_path, token=owner)
        assert expired["active"] is None and expired["graceEndsAt"] is None
        assert expired["terms"][0]["cancelledAt"] and expired["plan"]["code"] == "Free"
        assert call(admin_path, token=reviewer, base=base)["terms"][0]["revokedBy"]
        api(f"providers/{profile_id}/analytics", token=owner)
    print("PASS admin provider visibility, free Pro/Basic grants, checkout protection and immediate revocation")


    assert api(f"providers/{slug}")["isVerified"] is False
    verification_path = f"providers/{profile_id}/verification"
    upload_photo(base, verification_path, customer, status=404, purpose="Trade certificate", field="kind")
    application = upload_photo(base, verification_path, owner, purpose="Trade certificate", field="kind")
    verification_id = application["id"]
    assert application["status"] == "Pending" and "objectKey" not in application
    upload_photo(base, verification_path, owner, purpose="Trade certificate", field="kind", status=409)
    api(f"verification/{verification_id}/evidence", status=401)
    api(f"verification/{verification_id}/evidence", token=owner, status=403)
    assert api(f"verification/{verification_id}/evidence", token=reviewer)[:4] == b"RIFF"
    api(f"verification/{verification_id}/decision", "POST",
        {"outcome":"MoreInformation","reason":"Please include the certificate expiry date."}, reviewer, 204)
    api(f"verification/{verification_id}/evidence", token=reviewer, status=404)
    assert api(verification_path, token=owner)[0]["status"] == "MoreInformation"
    api(f"verification/{verification_id}/read", "POST", token=customer, status=404)
    api(f"verification/{verification_id}/read", "POST", token=owner, status=204)
    assert api(verification_path, token=owner)[0]["readAt"]
    replacement = upload_photo(base, verification_path, owner, purpose="Trade certificate", field="kind")
    api(f"verification/{replacement['id']}/decision", "POST",
        {"outcome":"Approved","reason":"Certification matches the provider."}, reviewer, 204)
    assert api(f"providers/{slug}")["isVerified"] is True
    reviewer_profile = api("providers", "POST", payload | {"name":"Reviewer personal profile"}, reviewer, 201)
    self_application = upload_photo(base, f"providers/{reviewer_profile['id']}/verification", reviewer,
                                    purpose="Licence", field="kind")
    assert all(row["id"] != self_application["id"] for row in api("verification/queue", token=reviewer))
    assert all(row["id"] != self_application["id"]
               for row in api("verification/queue?page=1&kind=Licence", token=reviewer)["items"])
    api(f"verification/{self_application['id']}/evidence", token=reviewer, status=404)
    api(f"verification/{self_application['id']}/decision", "POST",
        {"outcome":"Approved","reason":"Self-review prohibited."}, reviewer, 404)
    for _ in range(20):
        emails = [message for message in request(MAILPIT, "/api/v1/messages")["messages"]
                  if message["Subject"] == "Your Konaki provider verification was reviewed"
                  and any(recipient["Address"] == owner_mail for recipient in message["To"])]
        if len(emails) == 2:
            break
        time.sleep(1)
    else:
        raise AssertionError("Expected both verification outcome emails in Mailpit")
    print("PASS private verification evidence, self-review prohibition, history, badge and outcome emails")


    photo_path = f"providers/{profile_id}/photos"
    upload_photo(base, photo_path, customer, status=404, purpose="profile")
    upload_photo(base, photo_path, owner, status=400, purpose="profile", media=b"<svg/>")
    upload_photo(base, photo_path, owner, status=400, purpose="profile", media=photo_png(width=100000))
    upload_photo(base, photo_path, owner, status=400, purpose="profile", content_type="image/jpeg")
    image = upload_photo(base, photo_path, owner, purpose="profile")
    image_id = image["id"]
    assert image["status"] == "PendingReview" and "objectKey" not in image
    upload_photo(base, photo_path, owner, status=409, purpose="profile")
    api(f"photos/{image_id}/public", status=404)
    api(f"photos/{image_id}/private", token=customer, status=404)
    api(f"photos/{image_id}/approve", "POST", token=owner, status=403)
    assert any(photo["id"] == image_id for photo in api("photos/review-queue", token=reviewer))
    assert any(item["id"] == profile_id and item["pendingPhotos"] > 0
               for item in api("providers/reviews?page=1&filter=photos", token=reviewer)["items"])
    assert api(photo_path + "/review", token=reviewer)[0]["id"] == image_id
    api(photo_path + "/review", token=owner, status=403)
    preview = api(f"photos/{image_id}/review?thumbnail=true", token=reviewer)
    assert preview[:4] == b"RIFF" and preview[8:12] == b"WEBP"
    api(f"photos/{image_id}/approve", "POST", token=reviewer, status=204)
    published = api(f"photos/{image_id}/public")
    assert published[:4] == b"RIFF" and b"PRIVATE-METADATA" not in published
    assert api(photo_path)[0]["id"] == image_id

    portfolio_photo = upload_photo(base, photo_path, owner, purpose="portfolio")["id"]
    offering_path = f"providers/{profile_id}/offerings"
    service = {"kind":"listing","title":"Light fitting installation",
        "description":"Replace a single fitting.","category":"home","pricing":"StartingFrom",
        "price":190,"delivery":"OnSite","duration":"One hour","photoIds":[portfolio_photo]}
    api(offering_path, "POST", service, owner, 400)
    api(f"photos/{portfolio_photo}/approve", "POST", token=reviewer, status=204)
    api(offering_path, "POST", service, customer, 404)
    api(offering_path, "POST", service | {"pricing":"Quote"}, owner, 400)
    listing_id = api(offering_path, "POST", service, owner, 201)["id"]
    service_path = f"{offering_path}/{listing_id}"
    api(f"listings/{listing_id}", status=404)
    blocked_id = api(offering_path, "POST", service | {"category":"automotive"}, owner, 201)["id"]
    api(f"{offering_path}/{blocked_id}/publish", "POST", token=owner, status=409)
    api(f"{service_path}/publish", "POST", token=customer, status=404)
    api(f"{service_path}/publish", "POST", token=owner, status=204)
    listing = api(f"listings/{listing_id}")
    assert listing["photoIds"] == [portfolio_photo] and listing["businessPhone"] == payload["businessPhone"]
    assert api("listings?category=home&district=Berea")[0]["id"] == listing_id
    api(service_path, "PUT", service, owner, 409)
    api(f"{service_path}/pause", "POST", token=owner, status=204)
    api(f"listings/{listing_id}", status=404)
    api(service_path, "PUT", service | {"category":"automotive"}, owner, 409)
    api(service_path, "PUT", service | {"price":210}, owner, 204)
    api(f"{service_path}/publish", "POST", token=owner, status=204)
    assert api(f"listings/{listing_id}")["price"] == 210
    project = api(offering_path, "POST", {"kind":"project","title":"Kitchen lighting project",
        "description":"Replaced three fixtures.","photoIds":[portfolio_photo]}, owner, 201)["id"]
    api(f"{offering_path}/{project}/publish", "POST", token=owner, status=204)
    assert {item["id"] for item in api(offering_path)} == {project, listing_id}
    api(f"{offering_path}/{project}/archive", "POST", token=owner, status=204)
    api(f"{offering_path}/{project}/publish", "POST", token=owner, status=409)
    assert [item["id"] for item in api(offering_path)] == [listing_id]
    api(f"photos/{portfolio_photo}", "DELETE", token=owner, status=204)
    assert api(f"listings/{listing_id}")["photoIds"] == []
    more = [api(offering_path, "POST", service | {"photoIds": [], "title": title}, owner, 201)["id"]
            for title in ("Two light fittings", "Three light fittings")]
    api(f"{offering_path}/{more[0]}/publish", "POST", token=owner, status=204)
    api(f"{offering_path}/{more[1]}/publish", "POST", token=owner, status=409)
    assert len([item for item in api(offering_path) if item["kind"] == "listing"]) == 2
    api(f"{offering_path}/{more[0]}/pause", "POST", token=owner, status=204)
    images = [upload_photo(base, photo_path, owner, purpose="portfolio")["id"] for _ in range(6)]
    upload_photo(base, photo_path, owner, purpose="portfolio", status=409)
    api(f"photos/{images[0]}/approve", "POST", token=reviewer, status=204)
    api(f"photos/{images[0]}/portfolio-priority", "PUT", {"prioritised": True}, owner, 204)
    for image in images:
        api(f"photos/{image}", "DELETE", token=owner, status=204)
    print("PASS Free two-listing and six-photo limits")

    print("PASS service listings and portfolio projects, ownership, category limits, approved photos and lifecycle")



    visitor = str(uuid.uuid4())
    for token in (None, None, owner):
        api(f"providers/{profile_id}/presence", "POST", {"visitor": visitor}, token, 204)
    api(f"providers/{profile_id}/presence", "POST", {"visitor": str(uuid.uuid4())}, status=204)
    api(f"providers/{profile_id}/analytics", token=customer, status=404)
    api(f"providers/{profile_id}/analytics", status=401)
    api(f"providers/{profile_id}/analytics", token=owner)
    database = container.replace("-api-", "-db-")
    def test_sql(sql):
        return subprocess.check_output(
            ["docker", "exec", "-i", database, "psql", "-X", "-Aqt", "-v", "ON_ERROR_STOP=1",
             "-U", "postgres", "-d", "konaki"],
            input=sql, text=True,
        ).strip()

    def notice_count(subject):
        return sum(message["Subject"] == subject
                   and any(recipient["Address"] == owner_mail for recipient in message["To"])
                   for message in request(MAILPIT, "/api/v1/messages")["messages"])

    def wait_notice(subject):
        for _ in range(40):
            if notice_count(subject) == 1:
                return
            time.sleep(1)
        raise AssertionError(f"Expected one {subject!r} email")

    identifier = uuid.UUID(profile_id)
    payload_job = {
        "title": "Replace a ceiling light", "description": "Remove and replace one light fitting.",
        "district": "Maseru", "category": "home", "budget": 250,
        "deadline": (datetime.now(timezone.utc) + timedelta(days=2)).isoformat(),
    }
    for contact in ("Call +266 5000 1234", "test@example.com", "https://example.com/contact", "14 Pine Street"):
        api("jobs", "POST", payload_job | {"description": contact}, customer, 400)
    job = api("jobs", "POST", payload_job, customer, 201)
    job_id = job["id"]
    api(f"jobs/{job_id}", token=owner, status=404)
    api(f"jobs/{job_id}/publish", "POST", token=owner, status=404)
    job_image = upload_photo(base, f"jobs/{job_id}/images", customer)
    private_id = job_image["id"]
    assert job_image["status"] == "Private"
    assert api(f"photos/{private_id}/private", token=customer)[:4] == b"RIFF"
    api(f"photos/{private_id}/private", token=owner, status=404)
    api(f"photos/{private_id}/review", token=reviewer, status=404)
    api(f"photos/{private_id}/public", status=404)
    api(f"jobs/{job_id}/publish", "POST", token=customer, status=204)
    api(f"jobs/{job_id}/opportunity-photos", token=owner, status=404)
    api(f"jobs/{job_id}/contact-preferences", "PUT", {"sharePhotos": True}, customer, 204)
    assert api(f"jobs/{job_id}/opportunity-photos", token=owner) == [{"id": private_id}]
    assert api(f"jobs/{job_id}/opportunity-photos/{private_id}", token=owner)[:4] == b"RIFF"
    api(f"jobs/{job_id}/opportunity-photos/{private_id}", status=401)
    api(f"jobs/{job_id}/contact-preferences", "PUT", {"sharePhotos": False}, customer, 204)
    api(f"jobs/{job_id}/opportunity-photos/{private_id}", token=owner, status=404)

    upload_photo(base, f"jobs/{job_id}/images", customer, status=404)
    api(f"photos/{private_id}", "DELETE", token=owner, status=404)
    api(f"photos/{private_id}", "DELETE", token=customer, status=204)
    api(f"photos/{private_id}/private", token=customer, status=404)

    public = api(f"jobs/{job_id}", token=owner)
    assert public["postedBy"] == "Konaki customer" and "customerId" not in public
    assert customer_id not in str(public) and customer_mail not in str(public)
    assert api("jobs?district=Maseru")[0]["id"] == job_id
    quote = {"amount": 190, "description": "Includes the installation labour."}
    api(billing_path + "/free", "POST", token=owner, status=204)
    api(f"jobs/{job_id}/quotations", "POST", quote, owner, 403)
    direct_payload = {key: value for key, value in payload_job.items() if key != "category"} | {
        "providerId": profile_id, "requestType": "Quotation",
    }
    direct_requests = [api("service-requests", "POST", direct_payload, customer, 201)["id"] for _ in range(4)]
    for request_id in direct_requests[:2]:
        api(f"service-requests/{request_id}/quotations", "POST", quote, owner, 201)

    def compete_for_free_quota(request_id):
        return call(f"/api/marketplace/service-requests/{request_id}/quotations", method="POST", data=quote,
                    token=owner, status=(201, 403), base=base)

    with ThreadPoolExecutor(max_workers=2) as executor:
        assert sorted(executor.map(compete_for_free_quota, direct_requests[2:])) == [201, 403]
    assert api(billing_path, token=owner)["usage"]["direct"] == 3
    call("/api/me/workspaces/switch", method="POST", data={"workspaceId": "provider"}, token=owner, base=base)
    reveal_path = f"jobs/{job_id}/reveal-contact"
    api(reveal_path, "POST", token=owner, status=404)
    contact = {"whatsApp": "+26650000099"}
    api(f"jobs/{job_id}/contact-preferences", "PUT", contact, customer, 204)
    locked = api(reveal_path, "POST", token=owner, status=403)
    assert locked["code"] == "SUBSCRIPTION_UPGRADE_REQUIRED" and locked["price"] == 70
    api(billing_path + "/trial", "POST", token=owner, status=204)
    api(billing_path + "/trial", "POST", token=owner, status=409)
    assert api(billing_path, token=owner)["active"]["isTrial"]
    assert api(reveal_path, "POST", token=owner) == {"whatsapp": contact["whatsApp"]}
    assert contact["whatsApp"] not in str(api(f"jobs/{job_id}"))
    api(f"jobs/{job_id}/contact-preferences", "PUT", {}, customer, 204)
    api(reveal_path, "POST", token=owner, status=404)
    api(f"jobs/{job_id}/contact-preferences", "PUT", contact, customer, 204)
    audit = api(f"jobs/{job_id}/contact-reveals", token=customer)
    assert len(audit) == 1 and audit[0]["methods"] == "whatsapp" and contact["whatsApp"] not in str(audit)
    api(f"jobs/{job_id}/contact-reveals/{profile_id}/block", "POST", token=customer, status=204)
    api(reveal_path, "POST", token=owner, status=404)
    print("PASS Free quota, Pro trial, job-specific consent, revocation and blocking")

    api(f"jobs/{job_id}/quotations", "POST", quote, customer, 404)
    submitted = api(f"jobs/{job_id}/quotations", "POST", quote, owner, 201)
    api(f"jobs/{job_id}/quotations", "POST", quote, owner, 409)
    api(f"jobs/{job_id}/quotations", token=owner, status=404)
    quotations = api(f"jobs/{job_id}/quotations", token=customer)
    assert quotations[0]["id"] == submitted["id"] and quotations[0]["businessPhone"] == payload["businessPhone"]
    direct = {key: value for key, value in payload_job.items() if key != "category"} | {
        "providerId": profile_id, "requestType": "Quotation", "title": "Private ceiling repair",
    }
    api("service-requests", "POST", direct, status=401)
    api("service-requests", "POST", direct, owner, 400)
    api("service-requests", "POST", direct | {"description": customer_mail}, customer, 400)
    api("service-requests", "POST", direct | {"listingId": listing_id}, customer, 400)
    api("service-requests", "POST", direct | {"customerId": owner_id}, customer, 400)
    direct_id = api("service-requests", "POST", direct, customer, 201)["id"]
    direct_path = f"service-requests/{direct_id}"
    api(direct_path, status=401)
    api(direct_path, token=reviewer, status=404)
    api(f"jobs/{direct_id}", status=404)
    api(f"jobs/{direct_id}", token=customer, status=404)
    assert direct_id not in [item["id"] for item in api("jobs")]
    assert direct_id not in [item["id"] for item in api("jobs/mine", token=customer)]
    assert api("service-requests/mine", token=reviewer) == []
    incoming = api("service-requests/mine", token=owner)[0]
    assert incoming["id"] == direct_id and not incoming["sent"] and incoming["businessPhone"] is None
    assert "customerId" not in incoming and customer_id not in str(incoming) and customer_mail not in str(incoming)
    sent = api(direct_path, token=customer)
    assert sent["sent"] and sent["businessPhone"] == payload["businessPhone"]
    api(direct_path + "/decline", "POST", token=customer, status=404)
    api(direct_path + "/cancel", "POST", token=owner, status=404)
    api(f"jobs/{direct_id}/quotations", "POST", quote, owner, 404)
    api(direct_path + "/quotations", "POST", quote, reviewer, 404)
    api(direct_path + "/quotations", "POST", quote, customer, 404)
    direct_quote = api(direct_path + "/quotations", "POST", quote, owner, 201)
    api(direct_path + "/quotations", "POST", quote, owner, 409)
    assert api(direct_path, token=customer)["quote"]["amount"] == quote["amount"]
    assert api(direct_path + "/quotations", token=customer)[0]["id"] == direct_quote["id"]
    api(f"jobs/{direct_id}/quotations", token=customer, status=404)
    api(direct_path + "/cancel", "POST", token=customer, status=204)
    assert api(direct_path, token=owner)["status"] == "Cancelled"

    listing_request = {key: value for key, value in direct.items() if key != "providerId"} | {
        "listingId": listing_id, "requestType": "Booking",
    }
    booking_id = api("service-requests", "POST", listing_request, customer, 201)["id"]
    booking_path = f"service-requests/{booking_id}"
    booking = api(booking_path, token=owner)
    assert booking["listingTitle"] == service["title"] and booking["requestType"] == "Booking"
    api(booking_path + "/decline", "POST", token=owner, status=204)
    assert api(booking_path, token=customer)["status"] == "Declined"
    api(booking_path + "/quotations", "POST", quote, owner, 404)

    # Competing bids must remain private and only one can win, even with concurrent acceptance.
    _, bidder_email, bidder_password = new_account(base=base)
    bidder = login(bidder_email, bidder_password, base=base)["accessToken"]
    bidder_profile = api("providers", "POST", payload | {"name": "Second Electrical Provider"}, bidder, 201)["id"]
    api(f"providers/{bidder_profile}/submit", "POST", token=bidder, status=204)
    api(f"providers/{bidder_profile}/publish", "POST", token=reviewer, status=204)
    api(f"billing/providers/{bidder_profile}/trial", "POST", token=bidder, status=204)
    award_job = api("jobs", "POST", payload_job, customer, 201)["id"]
    api(f"jobs/{award_job}/publish", "POST", token=customer, status=204)
    api(f"jobs/{award_job}/quotations", "POST", quote | {"items": [{"label": "Labour", "amount": 1}]}, owner, 400)
    first = api(f"jobs/{award_job}/quotations", "POST",
                quote | {"items": [{"label": "Labour", "amount": 190}]}, owner, 201)["id"]
    second = api(f"jobs/{award_job}/quotations", "POST", quote | {"amount": 220}, bidder, 201)["id"]
    first_path, second_path = f"quotations/{first}", f"quotations/{second}"
    api(first_path, token=bidder, status=404)
    api(second_path, token=owner, status=404)
    api(first_path, token=reviewer, status=404)
    api(first_path + "/accept", "POST", {"version": 1}, owner, 404)
    api(first_path + "/request-changes", "POST", {"version": 1, "note": customer_mail}, customer, 400)
    api(first_path + "/request-changes", "POST", {"version": 1, "note": "Include removal of the old fitting."}, customer, 204)
    assert api(first_path, token=owner)["quote"]["status"] == "ChangesRequested"
    api(first_path + "/accept", "POST", {"version": 1}, customer, 409)
    terms = quote | {"amount": 210, "description": "Installation and removal of the old fitting."}
    api(first_path + "/revise", "POST", {"version": 1, "terms": terms}, owner, 204)
    details = api(first_path, token=customer)
    assert details["quote"]["version"] == 2 and details["quote"]["amount"] == 210
    assert details["history"][0]["items"] == [{"label": "Labour", "amount": 190}]
    api(first_path + "/accept", "POST", {"version": 1}, customer, 409)

    def accept_quote(item):
        path, version = item
        out = urllib.request.Request(base + "/api/marketplace/" + path + "/accept",
            data=json.dumps({"version": version}).encode(), method="POST",
            headers={"Authorization": f"Bearer {customer}", "Content-Type": "application/json"})
        try:
            with urllib.request.urlopen(out, timeout=15) as response:
                return response.status
        except urllib.error.HTTPError as error:
            return error.code

    with ThreadPoolExecutor(max_workers=2) as concurrent:
        assert sorted(concurrent.map(accept_quote, [(first_path, 2), (second_path, 1)])) == [204, 409]
    results = [api(path, token=customer)["quote"]["status"] for path in (first_path, second_path)]
    assert sorted(results) == ["Accepted", "Rejected"]
    assert api(f"jobs/{award_job}", token=customer)["status"] == "Awarded"
    api(f"jobs/{award_job}", status=404)
    winner = owner if results[0] == "Accepted" else bidder
    loser = bidder if winner == owner else owner
    bookings = api("bookings/mine", token=customer)
    booking_path = f"bookings/{bookings[0]['id']}"
    assert api("bookings/mine", token=loser) == []
    assert api("bookings/awards", token=winner)[0]["selected"]
    assert not api("bookings/awards", token=loser)[0]["selected"]
    api(f"bookings/awards/{award_job}/read", "POST", token=winner, status=204)
    appointment = datetime.now(timezone.utc).replace(microsecond=0) + timedelta(days=3)
    initial = appointment.isoformat()
    second_time = (appointment + timedelta(hours=1)).isoformat()
    api(booking_path + "/schedule", "PUT", {"proposedAt": initial}, customer, 204)
    api(booking_path + "/schedule", "PUT", {"proposedAt": second_time, "expectedAt": initial}, customer, 204)
    api(booking_path + "/confirm", "POST", {"proposedAt": initial}, winner, 409)
    api(booking_path + "/confirm", "POST", {"proposedAt": second_time}, loser, 409)
    calendar_options = {"enabled": True, "durationMinutes": 45, "noticeMinutes": 60, "bufferMinutes": 15}
    api("calendar", "PUT", calendar_options | {"windows": []}, winner, 204)
    api(booking_path + "/confirm", "POST", {"proposedAt": second_time}, winner, 409)
    windows = [{"startsAt": initial, "endsAt": (appointment + timedelta(days=1, hours=4)).isoformat()}]
    api("calendar", "PUT", calendar_options | {"windows": windows}, winner, 204)
    api(f"calendar/booking/{bookings[0]['id']}", token=loser, status=404)
    assert api(f"calendar/booking/{bookings[0]['id']}", token=customer)["durationMinutes"] == 45
    api(booking_path + "/confirm", "POST", {"proposedAt": second_time}, winner, 204)
    assert api("bookings/mine", token=customer)[0]["status"] == "Confirmed"
    def booking_state():
        return next(row for row in api("bookings/mine", token=customer) if row["id"] == bookings[0]["id"])

    version = booking_state()["version"]
    moved = (appointment + timedelta(days=1)).isoformat()
    api(booking_path + "/completion", "POST", {"version": version}, winner, 409)
    api(booking_path + "/reschedule", "PUT", {"version": version, "proposedAt": moved}, loser, 409)
    api(booking_path + "/reschedule", "PUT", {"version": version, "proposedAt": moved}, winner, 204)
    pending = booking_state()
    assert datetime.fromisoformat(pending["proposedAt"]) == datetime.fromisoformat(second_time)
    assert datetime.fromisoformat(pending["rescheduleAt"]) == datetime.fromisoformat(moved)
    api(booking_path + "/reschedule/respond", "POST", {"version": pending["version"], "accepted": True}, winner, 409)
    api(booking_path + "/reschedule/respond", "POST", {"version": version, "accepted": True}, customer, 409)
    api(booking_path + "/reschedule/respond", "POST", {"version": pending["version"], "accepted": False}, customer, 204)
    declined_time = booking_state()
    assert declined_time["rescheduleAt"] is None and declined_time["proposedAt"] == pending["proposedAt"]
    api(booking_path + "/reschedule", "PUT", {"version": declined_time["version"], "proposedAt": moved}, customer, 204)
    api(booking_path + "/reschedule/respond", "POST", {"version": booking_state()["version"], "accepted": True}, winner, 204)
    assert datetime.fromisoformat(booking_state()["proposedAt"]) == datetime.fromisoformat(moved)
    other_job = api("jobs", "POST", payload_job, customer, 201)["id"]
    api(f"jobs/{other_job}/publish", "POST", token=customer, status=204)
    other_quote = api(f"jobs/{other_job}/quotations", "POST", quote, winner, 201)["id"]
    api(f"quotations/{other_quote}/accept", "POST", {"version": 1}, customer, 204)
    other = next(row for row in api("bookings/mine", token=customer) if row["quotationId"] == other_quote)
    other_path = f"bookings/{other['id']}"
    api(other_path + "/schedule", "PUT", {"proposedAt": moved}, customer, 204)
    api(other_path + "/confirm", "POST", {"proposedAt": moved}, winner, 409)
    available_time = (appointment + timedelta(days=1, hours=2)).isoformat()
    api(other_path + "/schedule", "PUT", {"proposedAt": available_time, "expectedAt": moved}, customer, 204)
    api(other_path + "/confirm", "POST", {"proposedAt": available_time}, winner, 204)
    other = next(row for row in api("bookings/mine", token=customer) if row["id"] == other["id"])
    api(other_path + "/cancel", "POST", {"version": other["version"], "reason": "Schedule conflict"}, loser, 409)
    api(other_path + "/cancel", "POST", {"version": other["version"], "reason": "Schedule conflict"}, customer, 204)
    current_id, cancelled_id = uuid.UUID(bookings[0]["id"]), uuid.UUID(other["id"])
    test_sql(f"""UPDATE notifications.booking_reminders SET "ReadyAt" = now()
        WHERE "BookingId" IN ('{current_id}', '{cancelled_id}');""")
    for _ in range(35):
        counts = test_sql(f"""SELECT count(*) FILTER (WHERE "Status" = 'Sent'),
            count(*) FILTER (WHERE "Status" = 'Suppressed') FROM notifications.booking_reminders
            WHERE "BookingId" IN ('{current_id}', '{cancelled_id}');""")
        if counts == "2|4":
            break
        time.sleep(1)
    else:
        raise AssertionError(f"Expected reminders only for the new confirmed time, got {counts}")
    api(other_path + "/review", "POST", {"rating": 4, "comment": "A review"}, customer, 404)
    api(booking_path + "/review", "POST", {"rating": 5, "comment": "A review"}, customer, 404)

    test_sql(f"""UPDATE marketplace.bookings SET "ProposedAt" = now() - interval '1 hour'
        WHERE "Id" = '{uuid.UUID(bookings[0]['id'])}';""")
    version = booking_state()["version"]
    api(booking_path + "/completion", "POST", {"version": version}, customer, 409)
    api(booking_path + "/completion", "POST", {"version": version}, winner, 204)
    assert booking_state()["status"] == "CompletionRequested"
    version = booking_state()["version"]
    api(booking_path + "/completion/respond", "POST", {"version": version, "accepted": True}, winner, 409)
    api(booking_path + "/completion/respond", "POST", {"version": version, "accepted": False}, customer, 204)
    assert booking_state()["status"] == "Confirmed"
    api(booking_path + "/completion", "POST", {"version": booking_state()["version"]}, winner, 204)
    api(booking_path + "/completion/respond", "POST", {"version": booking_state()["version"], "accepted": True}, customer, 204)
    finished = booking_state()
    assert finished["status"] == "Completed" and finished["completedAt"] and finished["amount"] == bookings[0]["amount"]
    api(booking_path + "/reschedule", "PUT", {"version": finished["version"], "proposedAt": moved}, customer, 409)
    print("PASS participant-only rescheduling, stale revisions, two-party completion, and price preservation")
    review = {"rating": 5, "comment": "The work was completed carefully."}
    api(booking_path + "/review", "POST", review, winner, 404)
    api(booking_path + "/review", "POST", review | {"comment": customer_mail}, customer, 400)
    api(booking_path + "/review", "POST", review, customer, 201)
    api(booking_path + "/review", "POST", review, customer, 409)
    api(f"reviews/{current_id}/response", "POST", {"response": "Thank you for the review."}, loser, 404)
    api(f"reviews/{current_id}/response", "POST", {"response": "Thank you for the review."}, winner, 204)
    review_profile = profile_id if winner == owner else bidder_profile
    public_reviews = api(f"providers/{review_profile}/reviews")
    assert public_reviews["count"] == 1 and public_reviews["average"] == 5
    assert public_reviews["reviews"][0]["author"] == "Konaki customer"
    assert public_reviews["reviews"][0]["response"] == "Thank you for the review."
    assert customer_id not in str(public_reviews) and customer_mail not in str(public_reviews)
    print("PASS calendar constraints, cancellation, reminder delivery/suppression and anonymous completed-booking review")


    for _ in range(30):
        if test_sql(f"""SELECT count(*) FROM notifications.award_notices
            WHERE "JobId" = '{uuid.UUID(award_job)}' AND "EmailStatus" = 'Sent';""") == "2":
            break
        time.sleep(1)
    else:
        raise AssertionError("Expected both award emails to be sent")
    test_sql(f"""UPDATE billing.subscription_terms SET "StartsAt" = now() - interval '15 days',
        "EndsAt" = now() - interval '1 day' WHERE "ProviderId" = '{uuid.UUID(bidder_profile)}' AND "IsTrial";""")
    assert api(f"billing/providers/{bidder_profile}", token=bidder)["plan"]["code"] == "Free"
    api(f"jobs/{job_id}/quotations", "POST", quote, bidder, 403)
    print("PASS booking confirmation, participant privacy, stale schedule, award notices and expired trial")

    api(first_path + "/revise", "POST", {"version": 2, "terms": terms}, owner, 409)
    api(f"quotations/{direct_quote['id']}/withdraw", "POST", {"version": 1}, owner, 409)
    api(f"quotations/{submitted['id']}/withdraw", "POST", {"version": 1}, owner, 204)
    assert api(f"quotations/{submitted['id']}", token=customer)["quote"]["status"] == "Withdrawn"
    accepted_direct = api("service-requests", "POST", direct | {"requestType": "Custom"}, customer, 201)["id"]
    accepted_path = f"service-requests/{accepted_direct}"
    private_quote = api(accepted_path + "/quotations", "POST", quote, owner, 201)["id"]
    api(f"quotations/{private_quote}/accept", "POST", {"version": 1}, customer, 204)
    assert api(accepted_path, token=customer)["status"] == "Awarded"
    assert api(f"quotations/{private_quote}", token=owner)["quote"]["acceptedAt"]
    api(accepted_path, token=bidder, status=404)
    print("PASS private quotation history, change requests, stale version rejection and single-winner concurrent acceptance")

    api(f"providers/{profile_id}/pause", "POST", token=owner, status=204)
    assert api(direct_path, token=customer)["businessPhone"] is None
    api("service-requests", "POST", listing_request, customer, 404)
    print("PASS private direct requests, participant permissions, quotation reuse, cancellation and decline")
    assert api(f"jobs/{job_id}/quotations", token=customer)[0]["businessPhone"] is None
    api(f"listings/{listing_id}", status=404)
    assert not api(offering_path)
    api(f"photos/{image_id}/public", status=404)
    api(f"photos/{image_id}", "DELETE", token=owner, status=204)
    print("PASS media validation, sanitisation, quotas, review, private job photos and removal")
    api(f"jobs/{job_id}/close", "POST", token=customer, status=204)
    api(f"jobs/{job_id}", status=404)
    print("PASS anonymous jobs, contact filtering, owner-only quotations, and call permission changes")

    test_sql(f"""UPDATE billing.subscription_terms SET "StartsAt" = now() - interval '15 days',
        "EndsAt" = now() - interval '1 day' WHERE "ProviderId" = '{identifier}' AND "IsTrial";""")

    billing = f"billing/providers/{profile_id}"
    plans = api("billing/plans")
    assert plans["simulationEnabled"] and {plan["code"]: plan["monthlyPrice"] for plan in plans["plans"]} == {
        "Free":0, "Basic":30, "Pro":70}
    api(billing, token=customer, status=404)

    def start(plan, key=None, expected=201, method="MPesa"):
        return api(billing + "/checkout", "POST",
            {"plan":plan,"method":method,"key":key or str(uuid.uuid4())}, owner, expected)

    def simulate(invoice, scenario, token=owner, expected=200):
        return api(f"billing/checkout/{invoice}/simulate", "POST", {"scenario":scenario}, token, expected)

    api(billing + "/checkout", "POST",
        {"plan":"Basic","method":"BankCard","key":str(uuid.uuid4()),"cardNumber":"placeholder"}, owner, 400)
    key = str(uuid.uuid4())
    first = start("Basic", key)
    assert start("Basic", key, 200)["id"] == first["id"]
    start("Basic", key, 409, "BankCard")
    start("Pro", expected=409)
    simulate(first["id"], "success", customer, 404)
    assert simulate(first["id"], "pending")["status"] == "Pending"
    assert api(billing, token=owner)["active"] is None
    assert simulate(first["id"], "failure")["status"] == "Failed"
    assert simulate(first["id"], "success")["status"] == "Failed"
    cancelled = start("Basic")
    assert simulate(cancelled["id"], "cancel")["status"] == "Cancelled"
    expired = start("Basic")
    assert simulate(expired["id"], "expire")["status"] == "Expired"
    assert api(billing, token=owner)["active"] is None
    basic = start("Basic")
    assert simulate(basic["id"], "delayed")["confirmAt"]
    for _ in range(22):
        state = api(billing, token=owner)
        if state["active"]:
            break
        time.sleep(1)
    else: raise AssertionError("Delayed payment was not settled")
    assert state["active"]["plan"] == "Basic" and state["active"]["categoryLimit"] == 3
    assert simulate(basic["id"], "success")["status"] == "Succeeded"
    assert len([term for term in api(billing, token=owner)["terms"] if not term["complimentary"]]) == 1
    api(billing + "/categories", "PUT", {"categories":["automotive","cleaning","creative"]}, owner, 409)
    api(billing + "/categories", "PUT", {"categories":["automotive"]}, owner, 204)
    api(f"providers/{profile_id}", "PATCH", payload | {"category":"automotive"}, owner)
    assert api(billing, token=owner)["active"]["categories"] == ["home"]
    api(f"providers/{profile_id}", "PATCH", payload, owner)
    assert api(billing, token=owner)["active"]["categories"] == ["automotive"]

    api(f"providers/{profile_id}/submit", "POST", token=owner, status=204)
    api(f"providers/{profile_id}/publish", "POST", token=reviewer, status=204)
    subprocess.run(
        ["docker", "exec", "-i", database, "psql", "-X", "-v", "ON_ERROR_STOP=1", "-U", "postgres", "-d", "konaki"],
        input=f"""UPDATE marketplace.profile_visits SET "LastSeen" = now() - interval '31 minutes'
                  WHERE "ProviderId" = '{identifier}';""",
        text=True, check=True, stdout=subprocess.DEVNULL,
    )
    assert api(f"providers/{profile_id}/analytics", token=owner) == {"profileVisits": 2, "last30Days": 2, "viewingNow": 0}
    api(f"providers/{profile_id}/presence", "POST", {"visitor": visitor}, status=204)
    assert api(f"providers/{profile_id}/analytics", token=owner) == {"profileVisits": 3, "last30Days": 3, "viewingNow": 1}
    print("PASS private aggregates, deduplication, owner-view exclusion, live expiry, and repeat visits after inactivity")

    api(f"{offering_path}/{blocked_id}/publish", "POST", token=owner, status=204)
    assert api(f"listings/{blocked_id}")["category"] == "automotive"
    api(billing + "/categories", "PUT", {"categories":["cleaning"]}, owner, 204)
    api(f"listings/{blocked_id}", status=404)
    start("CategoryAddOn", expected=400)
    api(billing + "/categories", "PUT", {"categories":["automotive","cleaning"]}, owner, 204)
    assert api(f"listings/{blocked_id}")["category"] == "automotive"
    def publish_for_matching(**changes):
        match_job_id = api("jobs", "POST", payload_job | changes, customer, 201)["id"]
        api(f"jobs/{match_job_id}/publish", "POST", token=customer, status=204)
        return uuid.UUID(match_job_id)

    def wait_for_match_work(sql, expected):
        for _ in range(40):
            if test_sql(sql) == expected:
                return
            time.sleep(1)
        raise AssertionError(f"Expected matching worker result {expected!r}")

    def wait_for_event(match_job_id):
        wait_for_match_work(f'''SELECT "Failed" FROM marketplace.job_published_outbox
            WHERE "JobId" = '{match_job_id}' AND "FinishedAt" IS NOT NULL;''', "f")

    assert api("alerts/preferences", token=customer) is None
    assert api("alerts/preferences", token=owner) == {"email": False, "inApp": False}
    api("alerts/preferences", "PUT", {"email": True, "inApp": True}, owner, 204)
    basic_job = publish_for_matching()
    wait_for_event(basic_job)
    assert api("alerts", token=owner) == []
    assert str(basic_job) in [item["id"] for item in api("jobs")]
    api(f"jobs/{basic_job}/quotations", "POST", quote, owner, 201)
    api(f"jobs/{basic_job}/close", "POST", token=customer, status=204)
    used = api(billing, token=owner)["usage"]["bids"]
    for _ in range(15 - used):
        candidate = publish_for_matching()
        api(f"jobs/{candidate}/quotations", "POST", quote, owner, 201)
        api(f"jobs/{candidate}/close", "POST", token=customer, status=204)
    candidate = publish_for_matching()
    limited = api(f"jobs/{candidate}/quotations", "POST", quote, owner, 403)
    assert limited["resetAt"] and api(billing, token=owner)["usage"]["bids"] == 15
    api(f"jobs/{candidate}/close", "POST", token=customer, status=204)
    test_sql(f"""UPDATE marketplace.quotation_usage SET "CreatedAt" = now() - interval '45 days'
        WHERE "ProviderId" = '{identifier}' AND NOT "Direct";""")
    reset_job = publish_for_matching()
    api(f"jobs/{reset_job}/quotations", "POST", quote, owner, 201)
    api(f"jobs/{reset_job}/close", "POST", token=customer, status=204)
    assert api(billing, token=owner)["usage"]["bids"] == 1
    print("PASS Starter's fifteen-bid allowance and reset date")

    pro = start("Pro")
    assert pro["operation"] == "Upgrade" and simulate(pro["id"], "success")["status"] == "Succeeded"
    upgrade = api(billing, token=owner)
    assert upgrade["active"]["plan"] == "Pro" and upgrade["active"]["categoryLimit"] is None
    mismatched = publish_for_matching(district="Quthing")
    matched = publish_for_matching(category="automotive", district="Berea")
    wait_for_event(mismatched)
    wait_for_event(matched)
    alert_list = api("alerts", token=owner)
    assert [item["jobId"] for item in alert_list] == [str(matched)]
    assert not api("alerts", token=customer)
    api(f"alerts/opportunities/{matched}", token=customer, status=404)
    opportunity = api(f"alerts/opportunities/{matched}", token=owner)
    assert opportunity["postedBy"] == "Konaki customer" and customer_id not in str(opportunity)
    api(f"alerts/{matched}/read", "POST", token=reviewer, status=404)
    api(f"alerts/{matched}/read", "POST", token=owner, status=204)
    assert api("alerts", token=owner)[0]["readAt"]
    wait_notice("New Konaki job opportunity")
    wait_for_match_work(f'''SELECT "EmailStatus" FROM notifications.job_matches
        WHERE "JobId" = '{matched}';''', "Sent")

    api(f"jobs/{matched}/close", "POST", token=customer, status=204)
    api(f"alerts/opportunities/{matched}", token=owner, status=404)
    # Simulate a delivery retry that became due after the job closed.
    test_sql(f'''UPDATE notifications.job_matches SET "EmailStatus" = 'Pending', "EmailReadyAt" = now()
        WHERE "JobId" = '{matched}';''')
    wait_for_match_work(f'''SELECT "EmailStatus" FROM notifications.job_matches
        WHERE "JobId" = '{matched}';''', "Suppressed")
    assert notice_count("New Konaki job opportunity") == 1
    api("alerts/preferences", "PUT", {"email": False, "inApp": False}, owner, 204)
    muted = publish_for_matching()
    wait_for_event(muted)
    assert api("alerts", token=owner) == []
    assert test_sql(f'''SELECT count(*) FROM notifications.job_matches WHERE "JobId" = '{muted}';''') == "0"
    print("PASS Basic manual quoting, Pro matching by category and coverage, anonymity, preferences and closed-job suppression")

    downgrade = start("Basic")
    assert downgrade["operation"] == "Downgrade" and simulate(downgrade["id"], "success")["status"] == "Succeeded"
    schedule = api(billing, token=owner)
    assert schedule["active"]["plan"] == "Pro" and schedule["terms"][0]["plan"] == "Basic"
    assert schedule["terms"][0]["startsAt"] == schedule["active"]["endsAt"]
    assert len(schedule["terms"][0]["categories"]) == 2
    api(billing + "/cancel", "POST", token=owner, status=204)
    assert api(billing, token=owner)["active"]["cancelledAt"]
    assert api(f"listings/{blocked_id}")["id"] == blocked_id
    subprocess.run(
        ["docker", "exec", "-i", database, "psql", "-X", "-v", "ON_ERROR_STOP=1", "-U", "postgres", "-d", "konaki"],
        input=f"""UPDATE billing.subscription_terms SET "StartsAt" = now() - interval '45 days',
          "EndsAt" = now() - interval '44 days' WHERE "ProviderId" = '{identifier}';""",
        text=True, check=True, stdout=subprocess.DEVNULL,
    )
    assert api(billing, token=owner)["active"] is None
    api(f"listings/{blocked_id}", status=404)
    api(f"{offering_path}/{blocked_id}/pause", "POST", token=owner, status=204)
    api(f"{offering_path}/{blocked_id}/publish", "POST", token=owner, status=409)
    renewal = start("Basic", method="EcoCash")
    assert simulate(renewal["id"], "success")["status"] == "Succeeded"
    next_term = start("Basic")
    assert next_term["operation"] == "Renewal" and simulate(next_term["id"], "success")["status"] == "Succeeded"
    renewed = api(billing, token=owner)
    assert renewed["active"]["endsAt"] == renewed["terms"][0]["startsAt"]
    print("PASS simulated billing ownership, idempotency, outcomes, expiry, renewal and listing entitlements")

    # Advance the scheduled term and keep the data non-overlapping.
    current_id = uuid.UUID(renewed["active"]["id"])
    successor_id = uuid.UUID(renewed["terms"][0]["id"])
    test_sql(f"""
        UPDATE billing.subscription_terms SET "StartsAt" = now() - interval '30 days',
          "EndsAt" = now() - interval '20 days' WHERE "Id" = '{current_id}';
        UPDATE billing.subscription_terms SET "StartsAt" = now() - interval '10 days',
          "EndsAt" = now() + interval '2 days', "Categories" = ARRAY['automotive'] WHERE "Id" = '{successor_id}';
    """)
    reminder = "Your Konaki subscription is due for renewal"
    wait_notice(reminder)
    api(f"{offering_path}/{blocked_id}/publish", "POST", token=owner, status=204)
    test_sql(f"""UPDATE billing.subscription_terms SET "EndsAt" = now() - interval '1 hour'
                     WHERE "Id" = '{successor_id}';""")
    assert api(billing, token=owner)["plan"]["code"] == "Free"
    api(f"listings/{blocked_id}", status=404)
    expiry = "Your Konaki subscription has expired"
    wait_notice(expiry)
    for _ in range(20):
        count = test_sql(f"""SELECT COUNT(*) FROM billing.subscription_notices
            WHERE "TermId" = '{successor_id}' AND "CompletedAt" IS NOT NULL;""")
        if count == "2":
            break
        time.sleep(1)
    else:
        raise AssertionError("Expected both notices to be marked complete")
    assert notice_count(reminder) == notice_count(expiry) == 1
    print("PASS Free Forever fallback, listing expiry, renewal reminder and expiry email")

    quote_href = f"/marketplace/quotations/{submitted['id']}"
    notice = next(item for item in api("notifications", token=customer)["items"]
                  if item["href"] == quote_href and item["kind"] == "QuotationReceived")
    assert notice["readAt"] is None
    api(f"notifications/{notice['id']}/read", "POST", token=owner, status=404)
    api(f"notifications/{notice['id']}/read", "POST", token=customer, status=204)
    assert next(item for item in api("notifications", token=customer)["items"] if item["id"] == notice["id"])["readAt"]

    api(f"jobs/{job_id}", "DELETE", token=owner, status=404)
    api(f"jobs/{job_id}", "DELETE", token=customer, status=204)
    api(f"jobs/{job_id}", "DELETE", token=customer, status=404)
    api(f"jobs/{job_id}", token=customer, status=404)
    api(f"quotations/{submitted['id']}", token=owner, status=404)
    assert not any(item["href"] == quote_href for item in api("notifications", token=customer)["items"])
    deleted = [item for item in api("notifications", token=owner)["items"] if item["kind"] == "JobDeleted"]
    assert len(deleted) == 1 and deleted[0]["jobTitle"] == payload_job["title"] and deleted[0]["href"] is None
    assert not any(item["kind"] == "JobDeleted" for item in api("notifications", token=bidder)["items"])
    api("notifications/read-all", "POST", token=owner, status=204)
    assert api("notifications", token=owner)["unread"] == 0

    assert any(item["kind"] == "BookingConfirmed" and item["href"] == "/marketplace/bookings"
               for item in api("notifications", token=customer)["items"])
    api("admin/jobs?page=1", token=customer, status=403)
    api(f"admin/jobs/{award_job}", "DELETE", token=customer, status=403)
    draft = api("jobs", "POST", payload_job, customer, 201)["id"]
    api(f"admin/jobs/{draft}", "DELETE", token=reviewer, status=404)
    category = payload_job["category"]
    matches = api(f"admin/jobs?page=1&category={category}", token=reviewer)
    assert matches["total"] > 0 and all(item["category"] == category and item["id"] != draft for item in matches["items"])
    assert not api("admin/jobs?page=1&search=NoMatchingJob987", token=reviewer)["items"]
    api(f"admin/jobs/{award_job}", "DELETE", token=reviewer, status=204)
    assert all(booking["jobId"] != award_job for booking in api("bookings/mine", token=customer))
    for provider_token in (winner, loser):
        assert any(item["kind"] == "JobRemovedByModeration" and item["readAt"] is None
                   for item in api("notifications", token=provider_token)["items"])
    assert any(item["kind"] == "YourJobRemovedByModeration" for item in api("notifications", token=customer)["items"])
    print("PASS job deletion, bidder notifications, quotation links and recipient-only read state")

    owner_uuid = uuid.UUID(owner_id)
    file_keys = test_sql(f"""SELECT "ObjectKey" FROM marketplace.provider_verifications
        WHERE "OwnerId" = '{owner_uuid}';""").splitlines()
    assert file_keys
    for key in file_keys:
        subprocess.run(["docker", "exec", container, "test", "-f", f"/tmp/konaki-test-media/{key}"], check=True)

    endpoint = f"/api/admin/users/{owner_uuid}"
    call(endpoint, method="DELETE", data={"email": owner_mail}, token=customer, status=403, base=base)
    call(endpoint, method="DELETE", data={"email": customer_mail}, token=reviewer, status=400, base=base)
    second_deleted_id, _, _ = new_account(base=base)
    bulk = "/api/admin/users/bulk-delete"
    request_data = {"ids": [owner_id, second_deleted_id], "confirmation": "DELETE 2"}
    call(bulk, method="POST", data=request_data, token=customer, status=403, base=base)
    call(bulk, method="POST", data=request_data | {"confirmation": "DELETE 1"}, token=reviewer, status=400, base=base)
    call(bulk, method="POST", data=request_data | {"ids": [owner_id, str(uuid.uuid4())]}, token=reviewer, status=404, base=base)
    call(endpoint, token=reviewer, base=base)
    call(bulk, method="POST", data=request_data, token=reviewer, status=204, base=base)
    call(f"/api/admin/users/{second_deleted_id}", token=reviewer, status=404, base=base)
    call("/api/auth/me", token=owner, status=401, base=base)
    call(endpoint, token=reviewer, status=404, base=base)
    assert test_sql(f"""SELECT count(*) FROM marketplace.providers WHERE "OwnerId" = '{owner_uuid}';""") == "0"
    assert test_sql(f"""SELECT count(*) FROM identity.refresh_sessions WHERE "UserId" = '{owner_uuid}';""") == "0"
    assert any(entry["id"] == bidder_profile for entry in api("providers"))
    call(f"/api/admin/users/{customer_id}", token=reviewer, base=base)
    for _ in range(25):
        if test_sql("SELECT count(*) FROM marketplace.account_file_cleanup;") == "0":
            break
        time.sleep(1)
    else:
        raise AssertionError("Account files were not cleaned up")
    for key in file_keys:
        subprocess.run(["docker", "exec", container, "test", "!", "-e", f"/tmp/konaki-test-media/{key}"], check=True)
    print("PASS admin-only account deletion, session invalidation, database cleanup and physical file removal")




if __name__ == "__main__":
    with isolated_stack(include_marketplace=True) as (address, name):
        main(address, name)
