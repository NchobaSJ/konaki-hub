"""Privileged integration tests with a disposable PostgreSQL and API container."""

import os
import secrets
import subprocess
import time
import uuid
from contextlib import contextmanager

from email_verification import wait_api
from identity_access import call, login, new_account

PROJECT_NETWORK = "konaki_konaki-network"
API_DLL = "/app/src/Konaki.Api/bin/Debug/net10.0/Konaki.Api.dll"


def execute(*args, **kwargs):
    return subprocess.run(args, check=True, text=True, stdout=subprocess.DEVNULL, **kwargs)


@contextmanager
def isolated_stack(include_marketplace=False):
    suffix = uuid.uuid4().hex[:8]
    database = f"konaki-admin-db-{suffix}"
    api = f"konaki-admin-api-{suffix}"
    worker = f"konaki-admin-worker-{suffix}"
    password = secrets.token_hex(24)
    execute("docker", "run", "--rm", "-d", "--network", PROJECT_NETWORK, "--name", database,
            "--tmpfs", "/var/lib/postgresql/data", "-e", "POSTGRES_PASSWORD", "-e", "POSTGRES_DB=konaki",
            "postgis/postgis:17-3.5", env=os.environ | {"POSTGRES_PASSWORD": password})
    try:
        for _ in range(45):
            result = subprocess.run(["docker", "exec", database, "pg_isready", "-h", "127.0.0.1"],
                                    stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
            if result.returncode == 0:
                break
            time.sleep(1)
        else:
            raise AssertionError("Disposable PostgreSQL did not start")
        connection = f"Host={database};Port=5432;Database=konaki;Username=postgres;Password={password}"
        execute("docker", "compose", "exec", "-T", "konaki-api", "sh", "-ec",
                'read -r ConnectionStrings__DefaultConnection; export ConnectionStrings__DefaultConnection; '
                'exec dotnet ef database update --no-build --context KonakiIdentityDbContext --project src/Modules/Identity --startup-project src/Konaki.Api',
                input=connection + "\n")
        execute("docker", "compose", "exec", "-T", "konaki-api", "sh", "-ec",
                'read -r ConnectionStrings__DefaultConnection; export ConnectionStrings__DefaultConnection; '
                'exec dotnet ef database update --no-build --context MarketplaceDbContext '
                '--project src/Modules/Marketplace --startup-project src/Konaki.Api',
                input=connection + "\n")
        execute("docker", "compose", "run", "--rm", "-d", "--no-deps", "--name", api, "-p", "127.0.0.1::8080",
                "-e", "ConnectionStrings__DefaultConnection", "-e", "Marketplace__MediaPath=/tmp/konaki-test-media",
                "konaki-api", "dotnet", API_DLL,
                env=os.environ | {"ConnectionStrings__DefaultConnection": connection})
        try:
            address = subprocess.check_output(["docker", "port", api, "8080/tcp"], text=True).strip()
            base = "http://" + address
            wait_api(base)
            if include_marketplace:
                execute("docker", "compose", "run", "--rm", "-d", "--no-deps", "--name", worker,
                        "-e", "ConnectionStrings__DefaultConnection", "konaki-worker",
                        "dotnet", "/app/src/Konaki.Worker/bin/Debug/net10.0/Konaki.Worker.dll",
                        env=os.environ | {"ConnectionStrings__DefaultConnection": connection})
            try:
                yield base, api
            finally:
                if include_marketplace:
                    execute("docker", "stop", worker)
        finally:
            execute("docker", "stop", api)
    finally:
        execute("docker", "stop", database)


def test_access(base, container):
    admin, admin_email, secret = new_account(base=base)
    user, email, user_secret = new_account(base=base)

    def bootstrap(address, credential, expected=0):
        result = subprocess.run(["docker", "exec", "-i", "-e", f"KONAKI_BOOTSTRAP_EMAIL={address}",
                                 container, "dotnet", API_DLL, "bootstrap-admin"], input=credential + "\n",
                                text=True, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
        assert (result.returncode == 0) == (expected == 0), "Unexpected result from bootstrap command"

    bootstrap(admin_email, "incorrect", 1)
    bootstrap(admin_email, secret)
    bootstrap(admin_email, secret)
    bootstrap(email, user_secret, 1)

    owner_token = login(admin_email, secret, base=base)["accessToken"]
    user_token = login(email, user_secret, base=base)["accessToken"]
    protected = {"token": owner_token, "base": base}
    owner_profile = call("/api/auth/me", **protected)
    assert "SuperAdmin" in owner_profile["roles"]
    assert {item["id"] for item in call("/api/me/workspaces", **protected)["workspaces"]} == {"personal", "administration"}
    assert call("/api/me/workspaces/switch", method="POST", data={"workspaceId": "administration"},
                **protected)["currentWorkspace"]["id"] == "administration"
    roles = call("/api/admin/roles", **protected)
    super_admin = next(role for role in roles if role["name"] == "SuperAdmin")
    call("/api/admin/roles/" + super_admin["id"], method="DELETE", status=409, **protected)
    call(f"/api/admin/users/{admin}/roles/{super_admin['id']}", method="DELETE", status=403, **protected)
    call(f"/api/admin/users/{admin}/status", method="PATCH", data={"status": "Disabled"}, status=403, **protected)
    role = call("/api/admin/roles", method="POST", data={"name": "Account directory reader"}, status=201, **protected)
    role_url = "/api/admin/roles/" + role["id"]
    call(role_url + "/permissions", method="PUT", data={"keys": ["identity.fake.permission"]}, status=400, **protected)
    call(role_url + "/permissions", method="PUT", data={"keys": ["identity.users.read"]}, status=204, **protected)
    member = f"/api/admin/users/{user}/roles"
    call(member, method="POST", data={"roleId": role["id"]}, status=204, **protected)
    ordinary = {"token": user_token, "base": base}
    assert call("/api/admin/users", **ordinary)["total"] == 2
    call(member, method="POST", data={"roleId": super_admin["id"]}, status=403, **ordinary)
    call(role_url, method="DELETE", status=409, **protected)
    call(role_url + "/permissions", method="PUT", data={"keys": []}, status=204, **protected)
    call("/api/admin/users", status=403, **ordinary)
    assert [item["id"] for item in call("/api/me/workspaces", **ordinary)["workspaces"]] == ["personal"]
    call(member + "/" + role["id"], method="DELETE", status=204, **protected)
    call(role_url, method="DELETE", status=204, **protected)
    events = call("/api/admin/security-events", **protected)["items"]
    kinds = {event["eventType"] for event in events}
    assert {"bootstrap_superadmin", "role_created", "permissions_updated", "role_assigned", "role_revoked"} <= kinds
    print("PASS bootstrap, protected roles, admin workspace, custom permissions, immediate revocation, escalation denial and audit")


if __name__ == "__main__":
    with isolated_stack() as (address, name):
        test_access(address, name)
