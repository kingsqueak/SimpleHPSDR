# retro-shots

Renders the retro view's drawn controls (`src/SimpleHPSDR/Controls/Retro`) off-screen
(Avalonia headless, Skia): one of each on a sheet, at 1x and 3x, as PNGs. Before the
1x picture it also checks their input: wheel, drag, arrow keys, end stops, the two
halves of a dual knob, and a key's press, release, click and command. It exits 1 if
a check fails. Then it renders the whole panel (`Views/RetroMainView`) at 1100 and
3300 wide (`panel-1100.png`, `panel-3300.png`), to compare with the mockup.

It has its own bare application, so it never starts the engine, reads settings or
touches a radio.

    export PATH=/usr/local/share/dotnet:$PATH
    dotnet run --project tools/retro-shots -- /tmp/retro-shots
