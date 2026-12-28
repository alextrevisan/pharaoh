# Translations

Each `.po` file here is a language of the game. It shows up in *Options* by itself.

## A new language

1. Copy `messages.pot` to a file with the code of your language, such as `fr.po` or `es.po`
2. Open it with [Poedit](https://poedit.net), or with any editor of text, and set its language. The file must have a line `"Language: fr\n"` at the top
3. The first text, `English`, is the name of your language, in your language
4. Keep `{0}` and `{1}` in your texts: the game puts the numbers and names there. They may change places
5. Send it in a pull request. Texts that are not translated yet show up in English

## What is here

Only the texts of this project. Those of the original game are not, because they are not ours: the game reads them from the player's own copy.

## The texts of the original

The game reads them from the player's own copy, and shows them as they are there. To change them, write a file `languages/<code>.po` in the folder of the saved games, with the code of the language that is chosen in *Options*. Poedit opens it too.

There, each text goes by its place (`msgctxt`), such as `text/19/217` or `message/439/title`: the section and the line of `Pharaoh_Text.txt`, or the number and the part of the message. What is not there shows up as it is in the player's copy.

    msgctxt "text/2/0"
    msgid "Back"
    msgstr "Voltar"

If your file has texts copied from an edition of the original, please do not send it here. Translations of your own can go in `original/<code>.po`, where the place is the `msgid`.

## After changing texts of the game

    PHARAOH_DIR=/path/to/Pharaoh translations/update.py

It finds the texts of the scenes and those of the code, which go through `GameText.Own`, and adds what is new to every file. It needs Python and gettext.
