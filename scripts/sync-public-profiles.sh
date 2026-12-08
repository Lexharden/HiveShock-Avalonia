#!/usr/bin/env bash
# Copia al repo de descargas lo que es público:
#   profiles/  los perfiles de config/profiles/* (profile.json, effects.json, gifts.json). La web los lee de ahí
#              (número de efectos de cada juego) y el SDK los usa de ejemplo. Son los mismos archivos de cada zip.
#   sdk/       el SDK (protocolo, esquemas, herramienta y ejemplos), tal cual está en sdk/ de este repo.
# No copia código de la app: el repo del código es privado.
#
#   ./scripts/sync-public-profiles.sh <owner/repo> [versión]
#
# Necesita GH_TOKEN con Contents: Read and write en ese repo. Si no hay cambios, no hace commit.
set -euo pipefail

REPO="${1:?Falta el repositorio (owner/repo)}"
VER="${2:-}"
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
WORK="$(mktemp -d)"
trap 'rm -rf "${WORK}"' EXIT

git clone --quiet --depth 1 "https://x-access-token:${GH_TOKEN:?Falta GH_TOKEN}@github.com/${REPO}.git" "${WORK}/repo"

rm -rf "${WORK}/repo/profiles"
mkdir -p "${WORK}/repo/profiles"
for dir in "${ROOT}"/config/profiles/*/; do
  name="$(basename "${dir}")"
  [[ -f "${dir}effects.json" && -f "${dir}profile.json" && -f "${dir}gifts.json" ]] || continue
  mkdir -p "${WORK}/repo/profiles/${name}"
  cp "${dir}profile.json" "${dir}effects.json" "${dir}gifts.json" "${WORK}/repo/profiles/${name}/"
done

rm -rf "${WORK}/repo/sdk"
cp -R "${ROOT}/sdk" "${WORK}/repo/sdk"
find "${WORK}/repo/sdk" \( -name '__pycache__' -o -name '*.pyc' \) -prune -exec rm -rf {} +

cd "${WORK}/repo"
git add -A profiles sdk
if git diff --cached --quiet; then
  echo "Perfiles y SDK sin cambios en ${REPO}."
  exit 0
fi

git -c user.name="${GIT_AUTHOR_NAME:-github-actions[bot]}" \
    -c user.email="${GIT_AUTHOR_EMAIL:-41898282+github-actions[bot]@users.noreply.github.com}" \
    commit --quiet -m "Perfiles y SDK${VER:+ de HiveShock ${VER}}"
git push --quiet origin HEAD
echo "Perfiles y SDK actualizados en ${REPO}."
