#!/bin/sh
# Uso: sh construir-deb.sh /ruta/publish-linux /ruta/vistia-cami-os_amd64.deb
set -eu
[ "$#" -eq 2 ] || { printf '%s\n' 'Uso: construir-deb.sh PUBLISH_DIR SALIDA.deb' >&2; exit 2; }
publicado=$(readlink -f "$1")
salida=$2
origen=$(CDPATH= cd -- "$(dirname -- "$0")" && pwd)
trabajo=$(mktemp -d)
trap 'rm -rf "$trabajo"' EXIT
mkdir -p "$trabajo/root/DEBIAN" "$trabajo/root/usr/lib/vistia" \
    "$trabajo/root/usr/bin" "$trabajo/root/usr/share/applications" \
    "$trabajo/root/usr/share/icons/hicolor/256x256/apps" \
    "$trabajo/root/usr/share/nemo/actions" "$trabajo/root/usr/share/vistia/integraciones"
cp -a "$publicado/." "$trabajo/root/usr/lib/vistia/"
ln -s /usr/lib/vistia/vistia "$trabajo/root/usr/bin/vistia"
cp "$origen/vistia.desktop" "$trabajo/root/usr/share/applications/vistia.desktop"
cp "$origen/../../Assets/logo_vistia.png" "$trabajo/root/usr/share/icons/hicolor/256x256/apps/vistia.png"
cp "$origen/vistia.nemo_action" "$trabajo/root/usr/share/nemo/actions/vistia.nemo_action"
cp -a "$origen/nautilus" "$origen/dolphin" "$origen/thunar" "$trabajo/root/usr/share/vistia/integraciones/"
cp "$origen/debian/postinst" "$origen/debian/postrm" "$trabajo/root/DEBIAN/"
chmod 755 "$trabajo/root/DEBIAN/postinst" "$trabajo/root/DEBIAN/postrm" "$trabajo/root/usr/lib/vistia/vistia"
sed "s/^Installed-Size: 0$/Installed-Size: $(du -sk "$trabajo/root" | cut -f1)/" "$origen/debian/control" > "$trabajo/root/DEBIAN/control"
dpkg-deb --build --root-owner-group "$trabajo/root" "$salida"
