#!/usr/bin/env bash
# Renders src/slides/E-presentation.html to E-presentation.pdf with headless Chrome.
set -euo pipefail
cd "$(dirname "$0")/../.."  # the repository root

# Chrome's location differs by platform; override with CHROME=/path/to/chrome.
CHROME="${CHROME:-/Applications/Google Chrome.app/Contents/MacOS/Google Chrome}"

"$CHROME" --headless --disable-gpu --no-pdf-header-footer \
  --print-to-pdf="$PWD/E-presentation.pdf" \
  "file://$PWD/src/slides/E-presentation.html"
