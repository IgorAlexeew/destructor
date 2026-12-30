#!/usr/bin/env bash
# Enable the site after DNS is configured and the first build is running.
set -euo pipefail
cd "$(dirname "$0")"
[[ $EUID -eq 0 ]] || { echo 'Run as root' >&2; exit 1; }
address=${1:?Pass the expected public IPv4 address}
[[ $address =~ ^([0-9]{1,3}\.){3}[0-9]{1,3}$ ]] || { echo 'Invalid IPv4 address' >&2; exit 1; }
site=/etc/caddy/sites/destructor.caddy
main=/etc/caddy/Caddyfile
backup=/etc/caddy/Caddyfile.before-destructor
if [[ -e $site || -e $backup ]] || grep -Fq 'destructor.lucerna-studio.ru' "$main"; then
  echo 'A site or backup already exists. Review the current Caddy configuration.' >&2
  exit 1
fi
getent ahostsv4 destructor.lucerna-studio.ru | awk '{ print $1 }' | grep -Fx -- "$address" >/dev/null
curl -fsS --noproxy '*' --max-time 5 http://127.0.0.1:5187/health >/dev/null
cp -p "$main" "$backup"
candidate=$(mktemp /etc/caddy/destructor-XXXXXX)
trap 'rm -f -- "$candidate"' EXIT
cp -p "$main" "$candidate"
printf '\nimport /etc/caddy/sites/destructor.caddy\n' >> "$candidate"
install -D -o root -g root -m 0644 destructor.caddy "$site"
if ! caddy validate --config "$candidate" --adapter caddyfile; then
  rm -f -- "$site"
  exit 1
fi
mv "$candidate" "$main"
if ! systemctl reload caddy; then
  cp -p "$backup" "$main"
  rm -f -- "$site"
  systemctl reload caddy
  exit 1
fi
echo 'Caddy reloaded. Check https://destructor.lucerna-studio.ru/health after certificate issuance.'
