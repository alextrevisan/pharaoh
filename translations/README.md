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

The original was sold in several languages. In *Options*, after choosing yours, **Texts and videos** gets them from a copy of the game in that language: its CD, the image of one (`.iso`, `.nrg`, `.bin`...) or the folder where it is installed. Copies from before the Cleopatra expansion work too.

They are kept in `languages/<code>.po`, in the folder of the saved games, with the English texts beside them. The videos are copied too, and `ffmpeg` converts them while you play. What that copy did not have is empty there, and shows up in English. Open the file with Poedit to translate it or to change anything: importing again only replaces what the copy has.

That file has the texts of the original, so please do not send it here. A file `original/<code>.po` can have your own translations of what no copy has. There, each text goes by its place, such as `text/19/217` or `message/439/title`, and not by what it says in English.

## After changing texts of the game

    PHARAOH_DIR=/path/to/Pharaoh translations/update.py

It finds the texts of the scenes and those of the code, which go through `GameText.Own`, and adds what is new to every file. It needs Python and gettext.
