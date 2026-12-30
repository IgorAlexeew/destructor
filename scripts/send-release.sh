#!/usr/bin/env bash
set -euo pipefail

: "${DEPLOY_HOST:?Missing DEPLOY_HOST}"
: "${DEPLOY_HOST_KEY:?Missing DEPLOY_HOST_KEY}"
: "${DEPLOY_SSH_KEY:?Missing DEPLOY_SSH_KEY}"
operation=${1:-}
release=${2:-}
[[ $release =~ ^[0-9a-f]{40}-[1-9][0-9]{0,19}-[1-9][0-9]{0,5}$ ]] || { echo 'Invalid release ID' >&2; exit 1; }
[[ $DEPLOY_HOST =~ ^[a-zA-Z0-9][a-zA-Z0-9.-]+$ ]] || { echo 'Invalid host' >&2; exit 1; }
[[ $DEPLOY_HOST_KEY =~ ^ssh-ed25519[\ ][a-zA-Z0-9+/=]+$ ]] || { echo 'Invalid host key' >&2; exit 1; }

umask 077
identity=$(mktemp -d)
trap 'rm -f -- "$identity/key" "$identity/known_hosts"; rmdir -- "$identity"' EXIT
printf '%s\n' "$DEPLOY_SSH_KEY" > "$identity/key"
unset DEPLOY_SSH_KEY
printf '%s %s\n' "$DEPLOY_HOST" "$DEPLOY_HOST_KEY" > "$identity/known_hosts"
target=(ssh -T -o BatchMode=yes -o StrictHostKeyChecking=yes -o IdentitiesOnly=yes
  -o "UserKnownHostsFile=$identity/known_hosts" -o GlobalKnownHostsFile=/dev/null
  -o ConnectTimeout=15 -o ServerAliveInterval=20 -i "$identity/key" "destructor-publish@$DEPLOY_HOST")

case "$operation" in
  store)
    file=${3:?Missing archive}
    digest=$(sha256sum -- "$file" | cut -d' ' -f1)
    "${target[@]}" "store $release $digest" < "$file"
    ;;
  activate)
    : "${YANDEX_CLIENT_ID:?Missing YANDEX_CLIENT_ID}"
    : "${YANDEX_CLIENT_SECRET:?Missing YANDEX_CLIENT_SECRET}"
    python3 -c 'import json, os; print(json.dumps({"clientId": os.environ["YANDEX_CLIENT_ID"], "clientSecret": os.environ["YANDEX_CLIENT_SECRET"]}))' |
      "${target[@]}" "activate $release"
    ;;
  *) echo 'Use store or activate' >&2; exit 1 ;;
esac
