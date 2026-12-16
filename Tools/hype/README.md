# Hype images

Promo cards for sharing Water Road (1920x1080 JPGs with title, tagline and logo).

1. Take fresh HUD-free shots with the bots (see the `hype*` tests in Tools/test-play.ps1;
   bot commands `hud off`, `shot <path> 2`). Put them in Tools/hype/shots/ as JPG or PNG.
2. Edit cards.json: one entry per card (`shot`, `tag`, `title` with `\n` for line breaks, `sub`,
   `align` left/right, `style` feature/key/quote, `grade` warm/cool/night, optional `bright`,
   `blur`, `focus`).
3. `python Tools/hype/compose.py Tools/hype/cards.json Tools/hype/shots Tools/hype/out`
   (needs Pillow). Add card ids at the end to render only those. `all-cards.jpg` is a contact sheet.

Fonts are OFL (Google Fonts): Cinzel, Barlow Condensed, Chakra Petch, Nunito Sans.
The shots themselves live on branch `hype-media` (kept off main).
