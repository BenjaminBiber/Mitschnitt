#!/usr/bin/env bash
# Baut Mitschnitt.app (Apple Silicon), signiert das Bündel ad hoc und packt es mit Velopack.
#
#   ./scripts/build-macos.sh --version 1.0.0 [--no-pack] [--releases Releases] [--release-notes notes.md]
#
# Ergebnis: artifacts/Mitschnitt.app und, ohne --no-pack, die Velopack-Pakete (Kanal osx-arm64) in Releases/.
# Ohne Notarisierung braucht der erste Start Rechtsklick › Öffnen bzw. Systemeinstellungen › Datenschutz & Sicherheit
# oder: xattr -dr com.apple.quarantine /Applications/Mitschnitt.app
set -euo pipefail

VERSION=""
BUNDLE_ID="de.benjaminbiber.mitschnitt"
PACK=true
RELEASES="Releases"
NOTES=""
RID="osx-arm64"

while [ $# -gt 0 ]; do
  case "$1" in
    --version) VERSION="$2"; shift 2 ;;
    --bundle-id) BUNDLE_ID="$2"; shift 2 ;;
    --no-pack) PACK=false; shift ;;
    --releases) RELEASES="$2"; shift 2 ;;
    --release-notes) NOTES="$2"; shift 2 ;;
    -h|--help) sed -n '2,8p' "$0"; exit 0 ;;
    *) echo "Unbekanntes Argument: $1" >&2; exit 2 ;;
  esac
done

REPO_ROOT="$(cd "$(dirname "$0")/.." && pwd)"
if [ -z "$VERSION" ]; then
  VERSION="$(sed -n 's:.*<Version>\(.*\)</Version>.*:\1:p' "$REPO_ROOT/Directory.Build.props" | head -n 1)"
fi
if [ -z "$VERSION" ]; then
  echo "Keine Version: --version angeben oder <Version> in Directory.Build.props setzen." >&2
  exit 2
fi

ARTIFACTS="$REPO_ROOT/artifacts"
PUBLISH="$ARTIFACTS/publish/$RID"
APP="$ARTIFACTS/Mitschnitt.app"
ASSETS="$REPO_ROOT/src/Mitschnitt.App/Assets"

say() { printf '==> %s\n' "$1"; }

say "Publish $RID ($VERSION)"
rm -rf "$PUBLISH"
dotnet publish "$REPO_ROOT/src/Mitschnitt.Desktop/Mitschnitt.Desktop.csproj" \
  -c Release \
  -r "$RID" \
  --self-contained true \
  -p:PublishReadyToRun=true \
  -p:DebugType=None \
  -p:Version="$VERSION" \
  -o "$PUBLISH" \
  --nologo

say "Bündel"
rm -rf "$APP"
mkdir -p "$APP/Contents/MacOS" "$APP/Contents/Resources"
cp -R "$PUBLISH/." "$APP/Contents/MacOS/"
chmod +x "$APP/Contents/MacOS/Mitschnitt"
cp "$ASSETS/app.icns" "$APP/Contents/Resources/Mitschnitt.icns"
sed -e "s|@VERSION@|$VERSION|g" -e "s|@BUNDLE_ID@|$BUNDLE_ID|g" \
  "$REPO_ROOT/build/macos/Info.plist.template" > "$APP/Contents/Info.plist"
plutil -lint "$APP/Contents/Info.plist" >/dev/null

say "Ad-hoc-Signatur"
xattr -cr "$APP"
codesign --force --deep --sign - "$APP"
codesign --verify --deep --strict "$APP"

if [ "$PACK" = false ]; then
  printf '\n%s\n' "$APP"
  exit 0
fi

say "vpk pack"
# vpk legt UpdateMac ins Bündel und signiert danach neu: ohne Developer-ID ad hoc ("-"), mit Hardened Runtime und
# den .NET-Standard-Berechtigungen. MAC_SIGN_APP_IDENTITY setzt später eine Developer-ID ein.
extra=(--signAppIdentity "${MAC_SIGN_APP_IDENTITY:--}")
if [ -n "$NOTES" ]; then
  extra+=(--releaseNotes "$NOTES")
fi
vpk pack \
  --packId Mitschnitt \
  --packTitle Mitschnitt \
  --packVersion "$VERSION" \
  --packDir "$APP" \
  --mainExe Mitschnitt \
  --bundleId "$BUNDLE_ID" \
  --icon "$ASSETS/app.icns" \
  --channel "$RID" \
  --outputDir "$RELEASES" \
  "${extra[@]}"

printf '\n%s\n' "$APP"
ls -1 "$RELEASES"
