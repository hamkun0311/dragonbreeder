#!/bin/sh
set -eu
umask 077

PATH="/opt/homebrew/bin:$PATH"
export PATH
cd "$(dirname "$0")"
app_dir=$(pwd)
config_dir="$HOME/.config/dragonbreeder-dev"
credentials="$config_dir/api.env"
label=com.dragonbreeder.dev-api
domain="gui/$(id -u)"
agent_dir="$HOME/Library/LaunchAgents"
plist="$agent_dir/$label.plist"

test -f "$config_dir/postgres.env"
node=$(command -v node)
mkdir -p "$agent_dir"
if [ ! -f "$credentials" ]; then
    token=$(/usr/bin/openssl rand -hex 32)
    password=$(/usr/bin/openssl rand -hex 32)
    (set -C; printf 'API_TOKEN=%s\nAPI_DB_PASSWORD=%s\n' "$token" "$password" > "$credentials")
fi
chmod 600 "$credentials"
npm ci --omit=dev --ignore-scripts --no-audit --no-fund
npm run migrate

if launchctl print "$domain/$label" >/dev/null 2>&1; then
    launchctl bootout "$domain/$label"
fi
cat > "$plist" <<EOF
<?xml version="1.0" encoding="UTF-8"?>
<!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
<plist version="1.0">
<dict>
  <key>Label</key><string>$label</string>
  <key>ProgramArguments</key><array><string>$node</string><string>$app_dir/server.mjs</string></array>
  <key>WorkingDirectory</key><string>$app_dir</string>
  <key>RunAtLoad</key><true/>
  <key>KeepAlive</key><true/>
  <key>StandardOutPath</key><string>$config_dir/api.log</string>
  <key>StandardErrorPath</key><string>$config_dir/api-error.log</string>
</dict>
</plist>
EOF
plutil -lint "$plist"
launchctl bootstrap "$domain" "$plist"

for attempt in 1 2 3 4 5 6 7 8 9 10; do
    if curl -fsS --max-time 3 http://127.0.0.1:18080/healthz 2>/dev/null; then
        printf '\nDevelopment API ready at http://127.0.0.1:18080\n'
        exit 0
    fi
    sleep 2
done
echo "API did not become ready. Check $config_dir/api-error.log" >&2
exit 1
