#!/usr/bin/env bash
# Publish MightyOaks (version from manifest.json) to GitHub Release, Hexium, Thunderstore, and Nexus.
#
# Prerequisites:
#   - Git tag pushed (./package_release.sh && git push origin main --tags)
#   - GITHUB_TOKEN or `gh auth login` for GitHub Release
#   - HEXIUM_TOKEN: team API token from hexium.gg (team settings -> API tokens); see publish_hexium.py
#   - TCLI_AUTH_TOKEN from https://valheim.thunderstore.io/settings/access-tokens/
#   - Nexus: manual upload at https://www.nexusmods.com/valheim/mods/3269
set -euo pipefail

ROOT="$(cd "$(dirname "$0")" && pwd)"
VERSION="$(grep -oP '(?<="version_number": ")[^"]+' "$ROOT/manifest.json")"
ZIP="$ROOT/dist/lailoken-MightyOaks-${VERSION}.zip"
# Release notes: this version's README changelog entry.
NOTES="$(grep -m1 -F -- "- **${VERSION}**:" "$ROOT/README.md" | sed -E 's/^- \*\*[^*]+\*\*: //')"
NOTES="${NOTES:-MightyOaks $VERSION}"

"$ROOT/package_release.sh"

echo
echo "=== GitHub Release ==="
if command -v gh >/dev/null 2>&1 && gh auth status >/dev/null 2>&1; then
  gh release view "$VERSION" --repo lailoken/MightyOaks >/dev/null 2>&1 \
    && gh release upload "$VERSION" "$ZIP" --repo lailoken/MightyOaks --clobber \
    || gh release create "$VERSION" "$ZIP" \
         --repo lailoken/MightyOaks \
         --title "MightyOaks $VERSION" \
         --notes "$NOTES"
  echo "GitHub release: https://github.com/lailoken/MightyOaks/releases/tag/$VERSION"
else
  echo "Install and auth gh, or create release manually:"
  echo "  https://github.com/lailoken/MightyOaks/releases/new?tag=$VERSION"
  echo "  Upload: $ZIP"
fi

echo
echo "=== Hexium ==="
if [[ -n "${HEXIUM_TOKEN:-}" ]]; then
  python3 -I "$ROOT/publish_hexium.py" "$ZIP"
else
  python3 -I "$ROOT/publish_hexium.py" "$ZIP" --dry-run
  echo "Set HEXIUM_TOKEN to publish (hexium.gg: team settings -> API tokens), or upload manually:"
  echo "  https://valheim.hexium.gg/"
  echo "  Zip: $ZIP"
fi

echo
echo "=== Thunderstore ==="
if command -v tcli >/dev/null 2>&1 && [[ -n "${TCLI_AUTH_TOKEN:-}" ]]; then
  (cd "$ROOT/dist/staging" && tcli publish --token "$TCLI_AUTH_TOKEN")
  echo "Published to https://thunderstore.io/c/valheim/p/lailoken/MightyOaks/"
else
  echo "Upload manually (or: dotnet tool install -g tcli && export TCLI_AUTH_TOKEN=...):"
  echo "  https://thunderstore.io/package/create/"
  echo "  Zip: $ZIP"
fi

echo
echo "=== Nexus Mods ==="
echo "Upload manually at:"
echo "  https://www.nexusmods.com/valheim/mods/3269?tab=files"
echo "  File: $ZIP (or same contents: DLL + manifest + README + icon)"
echo
echo "Done. Package: $ZIP"
