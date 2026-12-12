#!/bin/bash
# Builds the Debian/Ubuntu package pdfpro9000_<version>_amd64.deb on Linux (or WSL) with the .NET SDK, dpkg-deb and
# python3.
# Usage: packaging/linux/build-deb.sh [output folder]   (default: packaging/linux/out)
#
# The package installs the self-contained app in /opt/pdfpro9000, a pdfpro9000 command, a desktop entry that offers
# the app for PDF files, a thumbnailer that gives file managers PDF previews, the browser host registered for Chrome,
# Chromium, Edge and Firefox, and a copy of the browser extension (a folder, and a zip for Firefox). Root isn't
# needed to build it.
set -euo pipefail

repo="$(cd "$(dirname "$0")/../.." && pwd)"
out="${1:-$repo/packaging/linux/out}"
version="$(sed -n 's:.*<Version>\(.*\)</Version>.*:\1:p' "$repo/PdfPro9000/PdfPro9000.csproj" | head -n 1)"
stage="$(mktemp -d)"
trap 'rm -rf "$stage"' EXIT
root="$stage/pdfpro9000_${version}_amd64"
app="$root/opt/pdfpro9000"
host_path="/opt/pdfpro9000/BrowserHost/PdfPro9000.BrowserHost"

dotnet publish "$repo/PdfPro9000/PdfPro9000.csproj" -c Release -p:Platform=x64 -r linux-x64 --self-contained true -o "$app"

# Native AOT needs clang on Linux; a self-contained single file starts nearly as fast and needs nothing extra.
dotnet publish "$repo/PdfPro9000.BrowserHost/PdfPro9000.BrowserHost.csproj" -c Release -p:Platform=x64 -r linux-x64 \
    --self-contained true -p:PublishAot=false -p:PublishSingleFile=true -o "$app/BrowserHost"

# GNOME runs thumbnailers in a sandbox that sees /usr but not /opt, so the thumbnailer and its libpdfium.so go
# under /usr/lib.
thumbnailer="$root/usr/lib/pdfpro9000/thumbnailer"
dotnet publish "$repo/PdfPro9000.Thumbnailer/PdfPro9000.Thumbnailer.csproj" -c Release -p:Platform=x64 -r linux-x64 \
    --self-contained true -p:PublishSingleFile=true -o "$thumbnailer"
rm -f "$thumbnailer/"*.xml
install -D -m 0644 "$repo/packaging/linux/pdfpro9000.thumbnailer" "$root/usr/share/thumbnailers/pdfpro9000.thumbnailer"

# The unit tests render with the app's JavaScript-enabled PDFium, so run the thumbnailer as packaged, with its own
# libpdfium.so, on a one-page PDF. A missing PDFium function or a broken library stops the build here.
smoke="$stage/thumbnailer-smoke"
mkdir -p "$smoke"
python3 - "$smoke/page.pdf" <<'PY'
import sys
objects = [b"<< /Type /Catalog /Pages 2 0 R >>",
           b"<< /Type /Pages /Kids [3 0 R] /Count 1 >>",
           b"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 200 300] /Contents 4 0 R >>"]
content = b"0 0 1 rg 20 20 160 260 re f"
objects.append(b"<< /Length %d >>\nstream\n%s\nendstream" % (len(content), content))
pdf, offsets = bytearray(b"%PDF-1.4\n"), []
for number, body in enumerate(objects, 1):
    offsets.append(len(pdf))
    pdf += b"%d 0 obj\n%s\nendobj\n" % (number, body)
xref = len(pdf)
pdf += b"xref\n0 %d\n0000000000 65535 f \n" % (len(objects) + 1)
pdf += b"".join(b"%010d 00000 n \n" % offset for offset in offsets)
pdf += b"trailer\n<< /Size %d /Root 1 0 R >>\nstartxref\n%d\n%%%%EOF\n" % (len(objects) + 1, xref)
open(sys.argv[1], "wb").write(pdf)
PY
"$thumbnailer/pdfpro9000-thumbnailer" -s 64 "$smoke/page.pdf" "$smoke/page.png" ||
    { echo "The packaged thumbnailer couldn't draw a test PDF." >&2; exit 1; }
[ "$(head -c 8 "$smoke/page.png" | od -An -tx1 | tr -d ' \n')" = "89504e470d0a1a0a" ] ||
    { echo "The packaged thumbnailer didn't write a PNG." >&2; exit 1; }

# The Windows host manifests name the host by a relative path; Linux browsers need absolute paths (written below).
rm -f "$app/BrowserHost/"*.json
find "$app" "$thumbnailer" -name '*.pdb' -delete

mkdir -p "$app/BrowserExtension"
(cd "$repo/BrowserExtension" && tar --exclude=./tests --exclude=./package.json -cf - .) | tar -xf - -C "$app/BrowserExtension"

# Firefox from Snap (Ubuntu's default) only gets the one file picked in "Load Temporary Add-on...", so manifest.json
# alone loads without its scripts. A single zip works there and in every other Firefox. Fixed dates and sorted names
# keep the zip the same from build to build.
python3 - "$app/BrowserExtension" "$app/BrowserExtension.zip" <<'PY'
import os, sys, zipfile
source, target = sys.argv[1], sys.argv[2]
names = sorted(os.path.relpath(os.path.join(folder, name), source).replace(os.sep, "/")
               for folder, _, files in os.walk(source) for name in files)
with zipfile.ZipFile(target, "w", zipfile.ZIP_DEFLATED) as archive:
    for name in names:
        entry = zipfile.ZipInfo(name, date_time=(1980, 1, 1, 0, 0, 0))
        entry.compress_type = zipfile.ZIP_DEFLATED
        entry.external_attr = 0o644 << 16
        with open(os.path.join(source, name), "rb") as data:
            archive.writestr(entry, data.read())
PY

chromium_manifest() {
    cat <<JSON
{
  "name": "com.pdfpro9000.open",
  "description": "Opens PDFs from the browser in PDF Pro 9000",
  "path": "$host_path",
  "type": "stdio",
  "allowed_origins": [
    "chrome-extension://aigpphdnalihgcbljkhahkcpbooalhob/"
  ]
}
JSON
}

for folder in etc/opt/chrome/native-messaging-hosts etc/chromium/native-messaging-hosts etc/opt/edge/native-messaging-hosts; do
    mkdir -p "$root/$folder"
    chromium_manifest > "$root/$folder/com.pdfpro9000.open.json"
done

mkdir -p "$root/usr/lib/mozilla/native-messaging-hosts"
cat > "$root/usr/lib/mozilla/native-messaging-hosts/com.pdfpro9000.open.json" <<JSON
{
  "name": "com.pdfpro9000.open",
  "description": "Opens PDFs from the browser in PDF Pro 9000",
  "path": "$host_path",
  "type": "stdio",
  "allowed_extensions": [
    "open@pdfpro9000"
  ]
}
JSON

doc="$root/usr/share/doc/pdfpro9000"
install -D -m 0644 "$repo/packaging/linux/copyright" "$doc/copyright"
install -m 0644 "$repo/PdfPro9000/Assets/Fonts/DancingScript-LICENSE.txt" "$doc/fonts-DancingScript-LICENSE.txt"
install -m 0644 "$repo/PdfPro9000/Assets/Fonts/FontAwesome-LICENSE.txt" "$doc/fonts-FontAwesome-LICENSE.txt"
install -m 0644 "$repo/licenses/Inter-LICENSE.txt" "$doc/fonts-Inter-LICENSE.txt"
# Debian policy wants a compressed changelog with a fixed timestamp, so the package builds the same way every time.
printf 'pdfpro9000 (%s) stable; urgency=medium\n\n  * Release %s.\n\n -- PDF Pro 9000 <packages@pdfpro9000.invalid>  %s\n' \
    "$version" "$version" "$(date -R -d @"${SOURCE_DATE_EPOCH:-$(git -C "$repo" log -1 --format=%ct)}")" | gzip -9n > "$doc/changelog.gz"

install -D -m 0644 "$repo/packaging/linux/pdfpro9000.desktop" "$root/usr/share/applications/pdfpro9000.desktop"
install -D -m 0644 "$repo/Assets/AppIcon-512.png" "$root/usr/share/icons/hicolor/512x512/apps/pdfpro9000.png"
mkdir -p "$root/usr/bin"
ln -s /opt/pdfpro9000/PdfPro9000 "$root/usr/bin/pdfpro9000"

# Files readable by everyone; only the programs executable.
find "$root" -type d -exec chmod 0755 {} +
find "$root" -type f -exec chmod 0644 {} +
chmod 0755 "$app/PdfPro9000" "$app/BrowserHost/PdfPro9000.BrowserHost" "$thumbnailer/pdfpro9000-thumbnailer"
[ -f "$app/createdump" ] && chmod 0755 "$app/createdump"

mkdir -p "$root/DEBIAN"
(cd "$root" && find . -path ./DEBIAN -prune -o -type f -printf '%P\0' | sort -z | xargs -0 md5sum) > "$root/DEBIAN/md5sums"
installed_size="$(du -sk --exclude=DEBIAN "$root" | cut -f1)"
sed -e "s/@VERSION@/$version/" -e "s/@SIZE@/$installed_size/" "$repo/packaging/linux/control.in" > "$root/DEBIAN/control"

mkdir -p "$out"
dpkg-deb --root-owner-group -Zxz --build "$root" "$out/pdfpro9000_${version}_amd64.deb"
