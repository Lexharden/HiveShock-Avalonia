#!/usr/bin/env bash
# Publica los archivos de artifacts/ como release vVER en un repositorio de GitHub (lo usa release.yml).
#
#   ./scripts/publish-release.sh <owner/repo> <versión> [sha-para-borradores]
#
# - Fuera de un tag (ejecución manual) crea un borrador. Con sha, el tag del borrador apunta a ese commit;
#   sin sha (repo de descargas, que no tiene el código), a la rama principal de ese repo.
# - Una versión con «-» (2.0.0-beta.1) sale como pre-release.
# - Si la release ya existe (relanzar el workflow, p. ej. para añadir el APK), sube los archivos encima.
# Necesita GH_TOKEN con permiso de escritura en el repo y release-notes.md en la carpeta actual.
set -euo pipefail

REPO="${1:?Falta el repositorio (owner/repo)}"
VER="${2:?Falta la versión}"
TARGET="${3:-}"

shopt -s nullglob
files=(artifacts/*)
if [[ ${#files[@]} -eq 0 ]]; then
  echo "ERROR: no hay artefactos"
  exit 1
fi

if existing=$(gh release view "v${VER}" --repo "${REPO}" --json isDraft --jq .isDraft 2>/dev/null); then
  # Una ejecución manual (borrador de prueba) nunca toca una release ya publicada: sus archivos son los que
  # descarga la gente. Solo se sube encima en un borrador o al relanzar el workflow del propio tag.
  if [[ "${existing}" != "true" && "${GITHUB_REF_TYPE:-}" != "tag" ]]; then
    echo "::warning::v${VER} ya está publicada en ${REPO}; una ejecución manual no la modifica."
    exit 0
  fi
  echo "La release v${VER} ya existe en ${REPO}: se suben los archivos encima."
  gh release upload "v${VER}" "${files[@]}" --repo "${REPO}" --clobber
  exit 0
fi

extra=()
if [[ "${GITHUB_REF_TYPE:-}" != "tag" ]]; then
  extra+=(--draft)
  if [[ -n "${TARGET}" ]]; then
    extra+=(--target "${TARGET}")
  fi
fi
# 2.0.0-alpha.1 / -beta.2 / -rc.1: pre-release, no se ofrece como la última estable.
if [[ "${VER}" == *-* ]]; then
  extra+=(--prerelease)
fi

gh release create "v${VER}" "${files[@]}" \
  --repo "${REPO}" \
  --title "HiveShock ${VER}" \
  --notes-file release-notes.md \
  "${extra[@]}"
echo "Publicada v${VER} en ${REPO}."
