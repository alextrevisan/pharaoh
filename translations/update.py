#!/usr/bin/env python3
"""Finds the texts of the game and brings every translation up to date.

Usage: PHARAOH_DIR=/path/to/Pharaoh translations/update.py   (needs gettext)

Only our own texts are here. Those of the original game are left out: the player's own copy has them.
"""
import glob
import os
import re
import subprocess
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
STRING = r'"((?:[^"\\]|\\.)*)"'

# Examples that the scenes only have for the editor, and that the game always writes over.
EXAMPLES = re.compile(
    r"\w+Header|\w+ Header|Title|Text|Line|Caption|Subtitle|Size|Service|Overlay|Overseer|Family|Is on|SenetHouses|Working\\nStages|Temple\\nComplexes"
    r"|Months\\nsince\\nFestival|Jan 2700 BC|Sep 2698 BC|.*\b\d[\d,.%]*\b.*(?:Deben|people|People|Months|malaria\.|city\.|Barley|Rating|comply).*|Dn 5000|0Db|Room for 0|12 Months"
    r"|Difficulty Level Normal|Profit this year: 0|Kingdom Rating 50|Those few people .*|You currently have no messages to read\.|0% of population.*")

# Texts that the game does not get through GameText.Own: files, and what comes before each of them.
OTHERS = [
    ("core/Simulation/Overlay.cs", r"=> "),
    ("core/Simulation/Overlays.cs", r"Say\("),
    ("Scripts/Core/Shortcuts.cs", r"(?:\w, |\}\", )"),
    ("Scripts/View/OptionsDialog.cs", r"IsImported \? "),
    ("Scripts/Core/Shortcuts.cs", r'(?:\w, |\}", )"\w[\w ]*", '),
]


# What the window that chooses files has, from Godot.
FILE_DIALOG = [
    "Path:", "Favorites:", "Recent:", "Directories & Files:", "File:", "Cancel", "Open", "Select Current Folder", "Select This Folder",
    "Go to previous folder.", "Go to next folder.", "Go to parent folder.", "Refresh files.", "(Un)favorite current folder.", "Create a new folder.",
    "Toggle the visibility of hidden files.", "View items as a grid of thumbnails.", "View items as a list.",
    "Toggle the visibility of the filter for file names.", "Sort files", "Filename Filter:", "Create Folder", "Name:", "Could not create folder.",
    "Sort by Name (Ascending)", "Sort by Name (Descending)", "Sort by Type (Ascending)", "Sort by Type (Descending)",
    "Sort by Modified Time (Newest First)", "Sort by Modified Time (Oldest First)", "All Files", "Image of a CD",
]


def lines_of_original():
    folder = os.environ.get("PHARAOH_DIR") or sys.exit("Set PHARAOH_DIR to the Pharaoh install folder")
    path = next(each for each in Path(folder).iterdir() if each.name.lower() == "pharaoh_text.txt")
    return {line.strip() for line in path.read_text("latin-1").splitlines()}


def find():
    """The texts, in order, with the files that have them."""
    found = {}

    def add(text, path):
        found.setdefault(text, []).append(path)

    for path in sorted(glob.glob("Scripts/**/*.cs", recursive=True)):
        for text in re.findall(r"\bOwn\(" + STRING, Path(path).read_text("utf-8")):
            add(text, path)
    for path, before in OTHERS:
        for text in re.findall(before + STRING, Path(path).read_text("utf-8")):
            if re.search(r"[A-Za-z]{2}", text) and "{(" not in text and not text.startswith("{"):
                add(text, path)
    originals = lines_of_original()
    properties = r"^(?:text|tooltip_text|placeholder_text|title|popup/item_\d+/text) = "
    for path in sorted(glob.glob("Ui/*.tscn")):
        scene = Path(path).read_text("utf-8")
        for text in re.findall(properties + STRING, scene, re.M):
            text = text.replace("\n", "\\n")
            if re.search(r"[A-Za-z]{2}", text) and text.strip() not in originals and not (EXAMPLES.fullmatch(text) and "instead of" not in text):
                add(text, path)
        # The names of the tabs are those of their nodes.
        for tabs in re.findall(r'^\[node name="(\w+)" type="TabContainer"', scene, re.M):
            for name in re.findall(r'^\[node name="([^"]+)" [^]]*parent="(?:[^"]*/)?' + tabs + '"', scene, re.M):
                add(name, path)
    for text in FILE_DIALOG:
        add(text, "Ui/options_dialog.tscn")
    return found


def main():
    os.chdir(ROOT)
    entries = ['msgid ""\nmsgstr ""\n"Content-Type: text/plain; charset=UTF-8\\n"\n"Content-Transfer-Encoding: 8bit\\n"\n',
               '#. The name of your language, in your language.\nmsgid "English"\nmsgstr ""\n']
    for text, paths in find().items():
        if text != "English":
            entries.append("".join(f"#: {path}\n" for path in dict.fromkeys(paths)) + f'msgid "{text}"\nmsgstr ""\n')
    template = Path("translations/messages.pot")
    template.write_text("\n".join(entries), "utf-8")
    for path in sorted(glob.glob("translations/*.po")):
        subprocess.run(["msgmerge", "--quiet", "--update", "--backup=none", "--no-fuzzy-matching", "--no-wrap", path, str(template)], check=True)
        subprocess.run(["msgattrib", "--no-obsolete", "--no-wrap", "-o", path, path], check=True)
        subprocess.run(["msgfmt", "--check-format", "--statistics", "-o", os.devnull, path], check=True)


if __name__ == "__main__":
    main()
