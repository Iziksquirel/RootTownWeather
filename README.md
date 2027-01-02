# Root Town - Weather and Time

A [ChaosGate](https://github.com/dotChaosGate/ChaosGate) plugin for .hack//Epitaph. It gives the root towns weather, and day and night, on your own screen.

- **Day and night:** a day and a night last 1 hour each, with half an hour of dusk and of dawn between them. At night the shops, the lamps and some windows light up. Λ Carmina Gadelica and Ω Lia Fail stay at night, as they always were.
- **Weather:** each town has its own, and it changes every half hour or so. Some of it is common, some is rare, and it is meant to be a surprise.
- **The same for everyone:** all players with the plugin see the same sky at the same time.
- **Δ Mac Anu's clock tower** shows the town's own time and strikes every six hours of it: twelve at noon and midnight, six at six.
- While Δ Mac Anu has its Christmas town, it gets winter weather.
- At New Year there are fireworks over Λ Carmina Gadelica, Θ Dun Loireag, Σ Fort Ouph and Ω Lia Fail: ten minutes every three hours, at 12, 3, 6 and 9 o'clock ET, from midnight as January 1, 2027 begins to the last show at 9 PM on January 8. The night begins with each show, and the sky stays free of rain and clouds for the rest of that half hour, and Carmina's airship stays at its stop until it is over.

It also leaves out the white flash over the whole screen in areas with thunder, and the pale haze on far houses in the root towns.

## Options

They are in the plugin's settings, and on the AddOns page if you have the [AddOns Menu](https://github.com/Iziksquirel/AddOnsMenu) plugin.

- **Weather:** everything in the root towns on or off.
- **Constellations:** the element symbols that sometimes show up in Λ Carmina Gadelica's sky.
- **Clock:** a digital clock right under the map, in fields and dungeons too. **Clock time** picks what it shows: TWT (The World Time, the root towns' own, where a day takes 3 real hours), your Local Time, or the Server Time (US Eastern; the BBS shows UTC). It takes on Custom HUD's look if you use that. Drag it anywhere while the ChaosGate menu is open; until then it sits under the map, also under the one from Area Map. It hides together with the map (right stick), and stays while Area Map shows its big map. It can also be set to show only in the menu: then it comes up with the main menu, even when the map is hidden, and is gone otherwise.
- **Sound volume:** a slider from off to 200% for the plugin's own sounds (rain, thunder, bell, fireworks), on top of the game's effects volume.
- **Thunder flash:** the game's white flash in areas with thunder. It is off unless you turn it on.
- **Rain and snow, Lightning, Night lights, Nights:** how heavy it looks on your screen. Less of what comes down or none of it, softer lightning and lamps or none, and nights that are less dark. The weather itself stays the same for everyone.
- **Back to default**

## What it changes, and what it doesn't

- Only what you see and hear. Nobody else sees it, unless they have the plugin too.
- Nothing is sent or received, nothing is automated, and no login data or server address is read. The weather is worked out from your PC's clock.
- No game files are changed, and none are included. One rare weather shows a model that is read from your own copy of the game's disc image. The sounds, rain too, and the moon are made by the plugin itself. The places of windows and lamps were measured in the game's town models.
- The sounds follow the game's volume settings: thunder is as loud as the effects, the bell as loud as the effects or the music, whichever is set higher.

## How it works

Instructions are replaced with `GameMemory.PatchCode` by jumps to blocks written with `GameMemory.WriteCodeCave`. Turning the plugin off restores all of them.

- **Sky, clouds, rain and lights** are triangles that the game draws in its own world, so houses stand in front of them. [`sky.asm`](dev/sky.asm) hands them to the game.
- **Colours of the hour:** the game works out the colours of a town anew for each picture. [`tone.c`](dev/tone.c) gives it other ones for the town's own parts, and a dimmer light for people. While your view stands still the game shows the last picture's parts again, so after a change two pictures are made anew.
- **Layers:** `Clouds.cs` moves Dun Loireag's own clouds behind the Chaos Gate's rings. The game paints them after the rings, which cut those off.
- **Fireworks:** `Berth.cs` keeps the town's own airship at its stop while they are on. Other plugins can read when that is from the AppDomain data `RootTownWeather.Fireworks` (`double[]`, start and end in pairs, seconds since 1970, UTC).
- **When:** `Clock.cs` and `Weather.cs` work out the hour and the weather from the time alone. Reading them spoils the surprise.
- [`build.py`](dev/build.py) puts the machine code of both files into `SkyCode.cs` and `ToneCode.cs`. `python3 dev/build.py check` compares it with what is there.
- [`test`](test/Test.cs) checks the clock, the weather and that what is drawn always fits.

Made for client 0.1.825a as updated on December 31, 2026. It is added only if the game code it relies on is exactly as in that version. After a game update it does nothing until it is updated, and says so. If a town looks different for an event, it stays as the game draws it.

## Build

With the .NET 8 SDK, against a ChaosGate checkout or an install:

```
dotnet build RootTownWeather -c Release -p:ChaosGateRepo=<full path to a ChaosGate checkout>
dotnet build RootTownWeather -c Release -p:ChaosGateFramework=<ChaosGate install>\framework
```

The test takes the same option: `dotnet run --project test -p:ChaosGateFramework=<ChaosGate install>\framework`

Written with AI (Claude).

## License

[MIT](LICENSE)
