#!/usr/bin/env bash
# First installation only. Run as root on the target Ubuntu server.
set -euo pipefail
umask 027
cd "$(dirname "$0")"
[[ $EUID -eq 0 ]] || { echo 'Run as root' >&2; exit 1; }
key=${1:?Pass the path to the dedicated public key}
ssh-keygen -l -f "$key" >/dev/null
read -r type value _ < "$key"
[[ $type == ssh-ed25519 && $value =~ ^[a-zA-Z0-9+/=]+$ ]] || { echo 'Expected an Ed25519 public key' >&2; exit 1; }

for file in /opt/destructor /etc/systemd/system/destructor.service /etc/sudoers.d/destructor \
            /usr/local/libexec/destructor-receive /usr/local/libexec/destructor_downloads.py \
            /srv/destructor /var/lib/destructor-publish /var/lib/destructor; do
  [[ ! -e $file && ! -L $file ]] || { echo "Already exists: $file" >&2; exit 1; }
done
for name in destructor destructor-publish; do
  if getent passwd "$name" >/dev/null || getent group "$name" >/dev/null; then
    echo "User or group already exists: $name" >&2
    exit 1
  fi
done
listeners=$(ss -H -ltn 'sport = :5187')
if [[ -n $listeners ]]; then echo 'Port 5187 is occupied' >&2; exit 1; fi
visudo -c -f destructor.sudoers
python3 -B -c 'import receive; assert hasattr(receive.tarfile, "data_filter")'
getent group caddy >/dev/null || { echo 'Install Caddy first' >&2; exit 1; }
template=$(mktemp)
trap 'rm -f -- "$template"' EXIT
python3 -B destructor_downloads.py > "$template"
useradd --system --user-group --no-create-home --home-dir /var/lib/destructor --shell /usr/sbin/nologin destructor
useradd --system --gid destructor --no-create-home --home-dir /var/lib/destructor-publish --shell /bin/sh destructor-publish
install -d -o destructor-publish -g destructor -m 0750 /opt/destructor /opt/destructor/releases
install -d -o destructor-publish -g destructor -m 0700 /opt/destructor/artifacts
install -d -o root -g root -m 0755 /var/lib/destructor-publish /var/lib/destructor-publish/.ssh
install -d -o root -g root -m 0755 /srv/destructor
install -d -o destructor-publish -g caddy -m 2750 /srv/destructor/public
install -o root -g root -m 0644 "$template" /srv/destructor/template.html
install -o root -g root -m 0644 ../clients/ui/update-key.pub /srv/destructor/update-key.pub
install -o root -g root -m 0644 -D destructor_downloads.py /usr/local/libexec/destructor_downloads.py
install -o root -g root -m 0755 -D receive.py /usr/local/libexec/destructor-receive
install -o root -g root -m 0440 destructor.sudoers /etc/sudoers.d/destructor
install -o root -g root -m 0644 destructor.service /etc/systemd/system/destructor.service
printf 'restrict,command="/usr/local/libexec/destructor-receive" %s %s destructor-delivery\n' "$type" "$value" \
  > /var/lib/destructor-publish/.ssh/authorized_keys
chmod 0644 /var/lib/destructor-publish/.ssh/authorized_keys
systemctl daemon-reload
systemctl enable destructor.service
echo 'The receiver is ready. API starts on first activation.'
