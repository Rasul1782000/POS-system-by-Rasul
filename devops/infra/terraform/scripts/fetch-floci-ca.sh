#!/usr/bin/env bash
set -euo pipefail

FLOCI_HOST="${FLOCI_HOST:-localhost}"
FLOCI_PORT="${FLOCI_PORT:-4577}"
CERT_PATH="${CERT_PATH:-./floci-az.crt}"
SYSTEM_CERT_PATH="${SYSTEM_CERT_PATH:-/usr/local/share/ca-certificates/floci-az.crt}"

FLOCI_HOST="${FLOCI_HOST#http://}"
FLOCI_HOST="${FLOCI_HOST#https://}"
FLOCI_HOST="${FLOCI_HOST%/}"

CERT_URL="http://${FLOCI_HOST}:${FLOCI_PORT}/_floci/tls-cert"

echo "[floci-ca] Fetching CA from ${CERT_URL}"

if ! command -v curl >/dev/null 2>&1; then
  echo "[floci-ca] ERROR: curl is required but was not found." >&2
  exit 1
fi

TMP_DIR="$(mktemp -d)"
trap 'rm -rf "${TMP_DIR}"' EXIT
TMP_CERT="${TMP_DIR}/floci-az.crt"

if ! curl -fsSL --retry 5 --retry-connrefused --retry-delay 2 "${CERT_URL}" -o "${TMP_CERT}"; then
  echo "[floci-ca] ERROR: could not download the certificate from ${CERT_URL}." >&2
  echo "[floci-ca] Start floci with: docker compose -f docker-compose.floci.yml up -d" >&2
  exit 1
fi

if ! grep -q -- '-----BEGIN CERTIFICATE-----' "${TMP_CERT}"; then
  echo "[floci-ca] ERROR: response was not a PEM certificate." >&2
  echo "[floci-ca] Check that FLOCI_AZ_TLS_ENABLED=true and that the URL is correct." >&2
  echo "[floci-ca] Response preview:" >&2
  head -c 500 "${TMP_CERT}" >&2 || true
  exit 1
fi

mkdir -p "$(dirname "${CERT_PATH}")"
cp "${TMP_CERT}" "${CERT_PATH}"
echo "[floci-ca] Saved a local copy to: ${CERT_PATH}"

SUDO=()
if [[ "$(id -u)" -ne 0 ]]; then
  SUDO=(sudo)
  echo "[floci-ca] Not running as root; using sudo to update the system trust store."
fi

if command -v update-ca-certificates >/dev/null 2>&1; then
    "${SUDO[@]}" mkdir -p "$(dirname "${SYSTEM_CERT_PATH}")"
  "${SUDO[@]}" cp "${TMP_CERT}" "${SYSTEM_CERT_PATH}"
  "${SUDO[@]}" update-ca-certificates
  echo "[floci-ca] Installed ${SYSTEM_CERT_PATH} and refreshed the CA bundle."
elif command -v update-ca-trust >/dev/null 2>&1; then
    RHEL_CERT="/etc/pki/ca-trust/source/anchors/floci-az.crt"
  "${SUDO[@]}" mkdir -p "$(dirname "${RHEL_CERT}")"
  "${SUDO[@]}" cp "${TMP_CERT}" "${RHEL_CERT}"
  "${SUDO[@]}" update-ca-trust extract
  echo "[floci-ca] Installed ${RHEL_CERT} and refreshed the CA bundle."
else
  echo "[floci-ca] WARNING: no known trust-store utility found." >&2
  echo "[floci-ca] You can instead export SSL_CERT_FILE to a bundle containing ${CERT_PATH}." >&2
fi

echo "[floci-ca] Done. Verify with:"
echo "[floci-ca]   curl -fsS https://${FLOCI_HOST}:${FLOCI_PORT}/_floci/info"
echo "[floci-ca] Then run: terraform init && terraform validate && terraform plan"
echo "[floci-ca] If the emulator regenerates its CA (e.g. data volume was removed), re-run this script."
