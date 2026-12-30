#!/usr/bin/env bash
set -euo pipefail

log() { printf '\033[1;36mdev-tunnel:\033[0m %s\n' "$*"; }

WEBPLAYER_DIR="UberStrike.Unity/Latest/WebPlayer"
CONFIG_XML="${WEBPLAYER_DIR}/UberStrike.xml"
WEBSERVICE_HEALTH_URL='http://localhost:9000/UberStrike.DataCenter.WebService.CWS.AuthenticationWebServiceContract.svc'
REALTIME_LOCAL_URL="${REALTIME_LOCAL_URL:-http://192.168.1.51:7350}"
REALTIME_JSON_PATHS="UberStrike.Unity/Latest/WebPlayer/StreamingAssets/nakama.json UberStrike.Unity/Assets/StreamingAssets/nakama.json"

usage() {
    cat <<EOF
Usage: ./dev-tunnel.sh [webplayer|webservice|realtime]

  webplayer   Cloudflare quick tunnel for the WebGL client (localhost:8000)
  webservice  Cloudflare quick tunnel for the Windows webservice (localhost:9000),
              updates WebServiceBaseUrl in ${CONFIG_XML}
  realtime    Cloudflare quick tunnel for the local realtime server
              (${REALTIME_LOCAL_URL}), writes the tunnel URL into the client's
              nakama.json so the game dials it directly (pinned endpoint)

If no option is given, you are prompted to choose.
EOF
}

start_webplayer() {
    # make sure the local WebGL server is running on http://localhost:8000
    if ! curl -fsS -o /dev/null http://localhost:8000/ 2>/dev/null; then
        log 'webplayer server not running, starting webplayer_serve.py'
        nohup python3 webplayer_serve.py >/tmp/webplayer_serve.log 2>&1 &
        for _ in $(seq 1 30); do
            curl -fsS -o /dev/null http://localhost:8000/ 2>/dev/null && break
            sleep 1
        done
    fi
    if ! curl -fsS -o /dev/null http://localhost:8000/ 2>/dev/null; then
        log 'ERROR: webplayer not reachable on http://localhost:8000' >&2
        exit 1
    fi
    log 'local webplayer running on http://localhost:8000'

    log 'starting cloudflared tunnel for webplayer (localhost:8000)'
    docker rm -f cloudflared-webplayer >/dev/null 2>&1 || true
    docker run -d --name cloudflared-webplayer --network host \
        cloudflare/cloudflared:latest tunnel --no-autoupdate --url http://localhost:8000 \
        >/dev/null

    URL=""
    for _ in $(seq 1 60); do
        URL="$(docker logs cloudflared-webplayer 2>&1 | grep -oE 'https://[a-z0-9-]+\.trycloudflare\.com' | head -1 || true)"
        [ -n "$URL" ] && break
        sleep 2
    done
    if [ -z "$URL" ]; then
        log 'ERROR: no tunnel URL, check "docker logs cloudflared-webplayer"' >&2
        exit 1
    fi

    cat <<EOF

Tunnel ready:
  WebGL client:  ${URL}

Open this URL on the iPhone — it is HTTPS (Cloudflare edge) and forwards
to the local http://localhost:8000 webplayer.

Stop the tunnel: docker rm -f cloudflared-webplayer
Tunnel logs:     docker logs -f cloudflared-webplayer
EOF
}

webservice_reachable() {
    local url code
    # Self-hosted WcfSvcHost returns 400 for the .svc path without trailing slash
    # (normal for basicHttpBinding); the trailing-slash URL returns 200.
    # IIS may answer either form, so accept a 2xx/3xx from both.
    for url in "${WEBSERVICE_HEALTH_URL}/" "${WEBSERVICE_HEALTH_URL}"; do
        code="$(curl -sS -o /dev/null --max-time 5 -w '%{http_code}' "$url" 2>/dev/null || true)"
        case "$code" in
            2??|3??) return 0 ;;
        esac
    done
    return 1
}

start_webservice() {
    if ! webservice_reachable; then
        log 'ERROR: webservice not reachable on http://localhost:9000 (Windows VM WCF/IIS).' >&2
        log '       Start the Windows container and make sure the webservice listens on port 9000.' >&2
        exit 1
    fi
    log 'local webservice running on http://localhost:9000'

    log 'starting cloudflared tunnel for webservice (localhost:9000)'
    docker rm -f cloudflared-ws >/dev/null 2>&1 || true
    docker run -d --name cloudflared-ws --network host \
        cloudflare/cloudflared:latest tunnel --no-autoupdate --url http://localhost:9000 \
        >/dev/null

    WS_URL=""
    for _ in $(seq 1 60); do
        WS_URL="$(docker logs cloudflared-ws 2>&1 | grep -oE 'https://[a-z0-9-]+\.trycloudflare\.com' | head -1 || true)"
        [ -n "$WS_URL" ] && break
        sleep 2
    done
    if [ -z "$WS_URL" ]; then
        log 'ERROR: no webservice tunnel URL, check "docker logs cloudflared-ws"' >&2
        exit 1
    fi

    # The WebGL build config URL is NOT touched here: the Dev WebGL build
    # hardcodes the webservice URL in SceneExporter
    # (GetWebserviceBaseUrl -> WebserviceLocation.Localhost).

    cat <<EOF

Tunnel ready:
  Webservice:    ${WS_URL}/

Update the hardcoded URL in SceneExporter.cs
(WebserviceLocation.Localhost) and the build config
(${CONFIG_XML}) if this URL changed, then rebuild.

Requirements for login to work from the phone:
  - the webservice must serve CORS headers (payment branch Global.asax, see
    windows-docker/shared/handover-cors-deploy.md)
  - the test account must exist in the DB the IIS webservice uses

Stop the tunnel: docker rm -f cloudflared-ws
Tunnel logs:     docker logs -f cloudflared-ws
EOF
}

start_realtime() {
    if ! curl -fsS -o /dev/null "${REALTIME_LOCAL_URL}/healthcheck" 2>/dev/null; then
        log "ERROR: realtime server not reachable on ${REALTIME_LOCAL_URL}/healthcheck" >&2
        log '       Start it: cd photon-migration/nakama/server && docker compose up -d' >&2
        exit 1
    fi
    log "local realtime server running on ${REALTIME_LOCAL_URL}"

    log 'starting cloudflared tunnel for realtime'
    docker rm -f cloudflared-realtime >/dev/null 2>&1 || true
    docker run -d --name cloudflared-realtime --network host \
        cloudflare/cloudflared:latest tunnel --no-autoupdate --url "${REALTIME_LOCAL_URL}" \
        >/dev/null

    URL=""
    for _ in $(seq 1 60); do
        URL="$(docker logs cloudflared-realtime 2>&1 | grep -oE 'https://[a-z0-9-]+\.trycloudflare\.com' | head -1 || true)"
        [ -n "$URL" ] && break
        sleep 2
    done
    if [ -z "$URL" ]; then
        log 'ERROR: no tunnel URL, check "docker logs cloudflared-realtime"' >&2
        exit 1
    fi

    # Pin the client to the tunnel: 'endpoint' ignores the DB row for the dial
    # target (Pinned=true), Cloudflare serves a real cert (works on iOS too).
    JSON="{\"devAuth\":true,\"endpoint\":\"${URL}\"}"
    for p in $REALTIME_JSON_PATHS; do
        if [ -f "$p" ] || [ -d "$(dirname "$p")" ]; then
            mkdir -p "$(dirname "$p")"
            printf '%s' "$JSON" > "$p"
            log "wrote $p"
        fi
    done

    cat <<EOF

Tunnel ready:
  Realtime (in-game): ${URL}

The client's nakama.json now pins the endpoint to this URL, so the game
dials the realtime server through Cloudflare (real TLS cert, works from anywhere and on
iOS). Reload the game page to pick it up.

Stop the tunnel: docker rm -f cloudflared-realtime
Tunnel logs:     docker logs -f cloudflared-realtime
EOF
}

ACTION="${1:-}"

if [ -z "$ACTION" ]; then
    printf 'Select tunnel:\n  (1) webplayer\n  (2) webservice\n  (3) realtime\nChoice: '
    read -r CHOICE
    case "$CHOICE" in
        1|webplayer) ACTION="webplayer" ;;
        2|webservice) ACTION="webservice" ;;
        3|realtime) ACTION="realtime" ;;
        *) log "invalid choice: $CHOICE" >&2; exit 1 ;;
    esac
fi

case "$ACTION" in
    webplayer) start_webplayer ;;
    webservice) start_webservice ;;
    realtime) start_realtime ;;
    -h|--help|help) usage ;;
    *) usage >&2; exit 1 ;;
esac
