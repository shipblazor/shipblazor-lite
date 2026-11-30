#!/usr/bin/env bash
# Starts the app and opens the sign-up page.
# Usage: bash start.sh   (press Ctrl+C to stop)
cd "$(dirname "$0")"

if ! dotnet --list-sdks 2>/dev/null | grep -q '^10\.'; then
  echo "The .NET 10 SDK is needed: https://dotnet.microsoft.com/download/dotnet/10.0"
  echo "Install it, then run this again."
  exit 1
fi

echo
echo "  Starting SaaSStarter. The first start takes a minute or two."
echo "  Create an account on the page that opens. The confirmation email"
echo "  appears under Email outbox while you develop. Press Ctrl+C to stop."
echo

( for i in $(seq 1 300); do
    if curl -fsS http://localhost:5226/health >/dev/null 2>&1; then
      url=http://localhost:5226/Account/Register
      (command -v open >/dev/null && open "$url") || (command -v xdg-open >/dev/null && xdg-open "$url") || echo "  Open $url"
      break
    fi
    sleep 1
  done ) &

exec dotnet run --project src/SaaSStarter.Web --launch-profile http -- --urls=http://localhost:5226
