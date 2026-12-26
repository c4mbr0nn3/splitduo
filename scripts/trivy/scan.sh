#!/usr/bin/env bash
set -e

IMAGE_NAME="docker.io/aquasec/trivy:0.77.0@sha256:6c905f47039ccead7e05e9c452b9a880e02d5a410d7eb6b70fa71fd9f7f54a36"
SEVERITY="HIGH,CRITICAL"
FORMAT="table"
OUTPUT=""
REPO_ROOT="$(cd "$(dirname "$0")/../.." && pwd)"
DOCKER_CMD="$(command -v podman || command -v docker)"

while getopts "s:f:o:" opt; do
  case ${opt} in
    s) SEVERITY="$OPTARG" ;;
    f) FORMAT="$OPTARG" ;;
    o) OUTPUT="$OPTARG" ;;
    \?) echo "Usage: $0 [-s SEVERITY] [-f FORMAT] [-o OUTPUT_FILE]"; exit 1 ;;
  esac
done

"$DOCKER_CMD" image inspect "$IMAGE_NAME" >/dev/null 2>&1 || "$DOCKER_CMD" pull "$IMAGE_NAME"

# `.opencode` holds local agent tooling (gitignored, absent in CI); its
# lockfile would otherwise add unrelated HIGH findings to local runs.
TRIVY_ARGS=(fs /repo --severity "${SEVERITY}" --format "${FORMAT}" --skip-dirs .git --skip-dirs website --skip-dirs .opencode --ignorefile /repo/.trivyignore --exit-code 1)
[ -n "$OUTPUT" ] && TRIVY_ARGS+=(--output "/output/$(basename "$OUTPUT")")

echo "Running Trivy filesystem scan..."

if [ -n "$OUTPUT" ]; then
  "$DOCKER_CMD" run --rm \
    -v "${REPO_ROOT}:/repo:ro,z" \
    -v "$(dirname "$(realpath "$OUTPUT")"):/output" \
    "${IMAGE_NAME}" "${TRIVY_ARGS[@]}"
  echo "Report written to ${OUTPUT}"
else
  "$DOCKER_CMD" run --rm \
    -v "${REPO_ROOT}:/repo:ro,z" \
    "${IMAGE_NAME}" "${TRIVY_ARGS[@]}"
fi