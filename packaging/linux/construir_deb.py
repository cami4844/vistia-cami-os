#!/usr/bin/env python3
"""Crea un DEB binario estándar sin depender de dpkg-deb. Solo empaqueta; no instala."""
from __future__ import annotations

import gzip
import io
import os
from pathlib import Path
import shutil
import struct
import sys
import tarfile
import tempfile


def tar_gz_bytes(raiz: Path, solo: list[Path] | None = None, enlaces: dict[str, str] | None = None) -> bytes:
    salida = io.BytesIO()
    with gzip.GzipFile(filename="", mode="wb", fileobj=salida, mtime=0) as comprimido:
        with tarfile.open(fileobj=comprimido, mode="w", format=tarfile.GNU_FORMAT) as tar:
            rutas = solo if solo is not None else sorted(raiz.rglob("*"))
            for ruta in rutas:
                rel = "./" + ruta.relative_to(raiz).as_posix()
                info = tar.gettarinfo(str(ruta), arcname=rel)
                info.uid = info.gid = 0
                info.uname = info.gname = "root"
                info.mtime = 0
                if info.isdir():
                    info.mode = 0o755
                elif rel in {
                    "./postinst", "./postrm", "./usr/lib/vistia/vistia",
                    "./usr/share/vistia/integraciones/nautilus/Vistia",
                }:
                    info.mode = 0o755
                elif info.isfile():
                    info.mode = 0o644
                if ruta.is_file():
                    with ruta.open("rb") as flujo:
                        tar.addfile(info, flujo)
                else:
                    tar.addfile(info)
            for nombre, destino in (enlaces or {}).items():
                info = tarfile.TarInfo("./" + nombre)
                info.type = tarfile.SYMTYPE
                info.linkname = destino
                info.mode = 0o755
                info.size = 0
                tar.addfile(info)
    return salida.getvalue()


def miembro_ar(nombre: str, datos: bytes) -> bytes:
    cabecera = f"{nombre + '/':<16}{0:<12}{0:<6}{0:<6}{'100644':<8}{len(datos):<10}`\n".encode("ascii")
    return cabecera + datos + (b"\n" if len(datos) % 2 else b"")


def main() -> int:
    if len(sys.argv) != 4:
        print("Uso: construir_deb.py PUBLISH_DIR PACKAGING_LINUX_DIR SALIDA.deb", file=sys.stderr)
        return 2
    publicado = Path(sys.argv[1]).resolve()
    origen = Path(sys.argv[2]).resolve()
    salida = Path(sys.argv[3]).resolve()
    proyecto = origen.parents[1]
    if not (publicado / "vistia").is_file():
        raise SystemExit("Falta el apphost 'vistia' en la publicación")
    salida.parent.mkdir(parents=True, exist_ok=True)

    with tempfile.TemporaryDirectory(prefix="vistia-deb-") as temporal:
        base = Path(temporal)
        root = base / "root"
        debian = base / "DEBIAN"
        debian.mkdir()
        for rel in (
            "usr/lib/vistia", "usr/bin", "usr/share/applications",
            "usr/share/icons/hicolor/256x256/apps", "usr/share/nemo/actions",
            "usr/share/vistia/integraciones", "usr/share/doc/vistia-cami-os",
        ):
            (root / rel).mkdir(parents=True, exist_ok=True)
        shutil.copytree(publicado, root / "usr/lib/vistia", dirs_exist_ok=True)
        shutil.copy2(origen / "vistia.desktop", root / "usr/share/applications/vistia.desktop")
        shutil.copy2(proyecto / "Assets/logo_vistia.png", root / "usr/share/icons/hicolor/256x256/apps/vistia.png")
        shutil.copy2(origen / "vistia.nemo_action", root / "usr/share/nemo/actions/vistia.nemo_action")
        for carpeta in ("nautilus", "dolphin", "thunar"):
            shutil.copytree(origen / carpeta, root / "usr/share/vistia/integraciones" / carpeta)
        shutil.copy2(proyecto / "INFORME_LINUX.md", root / "usr/share/doc/vistia-cami-os/LEEME.md")
        shutil.copy2(proyecto / "DEPENDENCIAS_Y_LICENCIAS.md", root / "usr/share/doc/vistia-cami-os/DEPENDENCIAS.md")
        (root / "usr/share/doc/vistia-cami-os/copyright").write_text(
            "Vistia 1.2.7 · Powered by Cami-OS\n"
            "Las licencias y avisos de terceros se detallan en DEPENDENCIAS.md.\n",
            encoding="utf-8",
        )
        os.chmod(root / "usr/lib/vistia/vistia", 0o755)
        os.chmod(root / "usr/share/vistia/integraciones/nautilus/Vistia", 0o755)
        for nombre in ("postinst", "postrm"):
            shutil.copy2(origen / "debian" / nombre, debian / nombre)
            os.chmod(debian / nombre, 0o755)

        tamaño_kb = sum(p.stat().st_size for p in root.rglob("*") if p.is_file()) // 1024 + 1
        control = (origen / "debian/control").read_text(encoding="utf-8").replace(
            "Installed-Size: 0", f"Installed-Size: {tamaño_kb}"
        )
        (debian / "control").write_text(control, encoding="utf-8")
        control_tar = tar_gz_bytes(debian)
        data_tar = tar_gz_bytes(root, enlaces={"usr/bin/vistia": "/usr/lib/vistia/vistia"})
        paquete = b"!<arch>\n" + miembro_ar("debian-binary", b"2.0\n")
        paquete += miembro_ar("control.tar.gz", control_tar) + miembro_ar("data.tar.gz", data_tar)
        salida.write_bytes(paquete)
    print(f"{salida} ({salida.stat().st_size} bytes)")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
