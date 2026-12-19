#!/usr/bin/env bash
set -euo pipefail

cd /azp

: "${AZP_URL:?Falta AZP_URL}"
: "${AZP_POOL:?Falta AZP_POOL}"
: "${AZP_AGENT_NAME:?Falta AZP_AGENT_NAME}"
: "${AZP_TOKEN_FILE:?Falta AZP_TOKEN_FILE}"

if [[ ! -s "$AZP_TOKEN_FILE" || ! -r "$AZP_TOKEN_FILE" ]]; then
  echo "El fitxer del PAT no existeix, és buit o no es pot llegir." >&2
  exit 1
fi

export VSO_AGENT_IGNORE="AZP_TOKEN,AZP_TOKEN_FILE"

cleanup() {
  ./config.sh remove --unattended \
    --auth PAT \
    --token "$(cat "$AZP_TOKEN_FILE")" \
    || echo "No s’ha pogut desregistrar l’agent." >&2
}

# El PAT es comprova també si es conserva el registre local, perquè cal per desregistrar l’agent.
if [[ -f .agent ]]; then
  echo 'Es reutilitza el registre local de l’agent.'
else
  ./config.sh --unattended \
    --url "$AZP_URL" \
    --auth PAT \
    --token "$(cat "$AZP_TOKEN_FILE")" \
    --pool "$AZP_POOL" \
    --agent "$AZP_AGENT_NAME" \
    --work /azp/_work \
    --replace \
    --acceptTeeEula
fi

# Si el desregistre en sortir té èxit, la propera arrencada tornarà a registrar l’agent.
trap cleanup EXIT
trap 'exit 130' INT
trap 'exit 143' TERM

./run.sh &

wait $!