#!/usr/bin/env bash
# The keystore is only materialized on the trusted main-branch runner.
set -euo pipefail
umask 077
: "${ANDROID_HOME:?Missing Android SDK}"
: "${ANDROID_KEYSTORE_BASE64:?Missing Android signing keystore}"
: "${ANDROID_KEY_PASSWORD:?Missing Android signing password}"
input=${1:?Missing unsigned APK}
output=${2:?Missing output path}
key=$(mktemp)
trap 'rm -f -- "$key"' EXIT
printf '%s' "$ANDROID_KEYSTORE_BASE64" | base64 --decode > "$key"
unset ANDROID_KEYSTORE_BASE64
signer="$ANDROID_HOME/build-tools/35.0.1/apksigner"
"$signer" sign --ks "$key" --ks-type PKCS12 --ks-key-alias destructor \
  --ks-pass env:ANDROID_KEY_PASSWORD --key-pass env:ANDROID_KEY_PASSWORD \
  --v4-signing-enabled false --out "$output" "$input"
unset ANDROID_KEY_PASSWORD
"$signer" verify --verbose --print-certs "$output"
