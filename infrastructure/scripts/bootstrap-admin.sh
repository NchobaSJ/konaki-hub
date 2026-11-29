
#!/usr/bin/env bash

set -euo pipefail

# Konaki Administrator Bootstrap Script

cd "$HOME/Projects/konaki"

# Clear credentials when the script exits
trap 'unset konaki_admin_email konaki_admin_password' EXIT

echo "========================================"
echo "     KONAKI ADMINISTRATOR BOOTSTRAP"
echo "========================================"
echo

# Check if the API container is running
if ! docker compose ps --status running --services | grep -Fxq "konaki-api"; then
    echo "ERROR: konaki-api container is not running."
    echo "Run: docker compose up -d konaki-api"
    exit 1
fi

# Collect administrator credentials
read -r -p "Verified admin email: " konaki_admin_email
read -r -s -p "Account password: " konaki_admin_password
printf '\n'

# Validate input
if [[ -z "$konaki_admin_email" || -z "$konaki_admin_password" ]]; then
    echo "ERROR: Email and password are required."
    exit 1
fi

echo
echo "Bootstrapping administrator account..."
echo

# Execute administrator bootstrap
if printf '%s\n' "$konaki_admin_password" | docker compose exec -T \
    -e KONAKI_BOOTSTRAP_EMAIL="$konaki_admin_email" \
    konaki-api \
    dotnet /app/src/Konaki.Api/bin/Debug/net10.0/Konaki.Api.dll \
    bootstrap-admin; then

    echo
    echo "SUCCESS: Administrator bootstrap completed."
else
    echo
    echo "ERROR: Administrator bootstrap failed."
    exit 1
fi
