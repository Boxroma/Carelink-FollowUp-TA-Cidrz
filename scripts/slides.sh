#!/usr/bin/env bash
# Renders slides/E-presentation.html to E-presentation.pdf with headless Chrome.
set -euo pipefail
cd "$(dirname "$0")/.."

# Chrome's location differs by platform; override with CHROME=/path/to/chrome.
CHROME="${CHROME:-/Applications/Google Chrome.app/Contents/MacOS/Google Chrome}"

"$CHROME" --headless --disable-gpu --no-pdf-header-footer \
  --print-to-pdf="$PWD/E-presentation.pdf" \
  "file://$PWD/slides/E-presentation.html"
