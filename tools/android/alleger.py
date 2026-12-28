"""Allège l'application exportée : retire les bibliothèques statiques (.a), que Godot y laisse sans qu'elles servent.
Les dates sont aussi figées : un fichier inchangé reste identique d'une version à l'autre, et la mise à jour ne le retélécharge pas.
Usage : alleger.py entree.apk sortie.apk. Il reste ensuite à aligner et à signer."""
import sys
import zipfile

with zipfile.ZipFile(sys.argv[1]) as source, zipfile.ZipFile(sys.argv[2], "w") as target:
    for entry in sorted(source.infolist(), key=lambda e: e.filename):
        if entry.filename.endswith(".a") or entry.filename.startswith("META-INF/"):
            continue
        clean = zipfile.ZipInfo(entry.filename)
        clean.compress_type = entry.compress_type
        target.writestr(clean, source.read(entry), compresslevel=9)
