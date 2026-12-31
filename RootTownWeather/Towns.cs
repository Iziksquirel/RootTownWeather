using System.Numerics;

namespace RootTownWeather;

public static class Towns
{
    // Measured in the town's file. Its sky is 25,000 wide around (0, 3828), 12,696 high and stands on the ground, a little steeper than a ball;
    // these numbers keep everything within 0.94 of it. Below the ground the file has it all once more, upside down, as the reflection in the water.
    // The houses hide most of the sky from the streets. Looked at from 59 places: these two sides are the most open, 40 to 50 degrees up seen from more than half of them.
    public static readonly Town Carmina = new(3, "Carmina Gadelica", new(0, 3828), 23600, 12100, 0, 0.01f, new(0.20f, 0.24f, 0.36f), 260, 9000, 2600,
        [(1.57f, 0.24f), (3.19f, 0.24f)])
    {
        Skyline = true, Fires = -1.12f /* over the water beyond the Grunty stable */, Gate = new(0, 0, 0), ShipLight = new(0, -850, 1335), Windows = CarminaGlow.Windows,
        // the shops, in the colours of their own lamps: wep, fai, ite, sav, mag
        FogLights = [new(new(-6560, 6000, 240), new(1, 0.68f, 0.34f), 1050, new(1, 0)), new(new(-3600, 4240, 240), new(0.55f, 1, 0.80f), 1050, new(0, 1)), new(new(-3600, 7740, 240), new(1, 0.98f, 0.52f), 1050, new(0, -1)), new(new(1740, 6000, 240), new(1, 0.78f, 0.40f), 1050, new(-1, 0)), new(new(0, 10150, 240), new(1, 0.52f, 0.66f), 1050, new(0, -1))],
    };

    // The sky of Dun Loireag is 23,520 wide around the middle, 11,806 high, and closed at the top; its foot is far below the town. The sun stands at the
    // horizon all day long, over the sea of clouds, which lies 750 to 1,200 below the town.
    public static readonly Town DunLoireag = new(2, "Dun Loireag", new(0, 0), 23000, 12700, -1206, -0.02f, new(0.74f, 0.80f, 0.86f), 260, 8000, 2600,
        [(0.9f, 0.9f), (2.6f, 0.9f)])
    {
        Fires = -2.62f /* beyond the Grunty stable too, the most open side */, Gate = new(0, 4200, 0), Turns = [(Look.Clear, 5), (Look.Wind, 3), (Look.Sunbeams, 3), (Look.Rain, 4), (Look.Fog, 3), (Look.Snow, 2)], Cycle = true, SunSide = MathF.Atan2(-16000, -13600), SunColour = new(0.937f, 0.862f), AuroraSide = 1.45f,
        Night = new([new(-210, 0.135f, 0.20f, 0.38f), new(345, 0.25f, 0.24f, 0.31f), new(902, 0.62f, 0.35f, 0.243f), new(1380, 0.46f, 0.255f, 0.19f), new(1747, 0.31f, 0.18f, 0.15f), new(1977, 0.28f, 0.16f, 0.14f)],
            Cloud: new(0.24f, 0.33f, 0.60f), Ground: new(0.34f, 0.44f, 0.74f), Extra: new(0.42f, 0.46f, 0.66f), Water: new(0.40f, 0.52f, 0.80f), OnPeople: new(0.567f, 0.603f, 0.875f), SunOnPeople: new(0.378f, 0.489f, 0.767f)),
        // the shops, each from its own middle
        Lamps = [Shop(0.986f, 0.737f, 0.347f), Shop(0.933f, 0.522f, 0.492f), Shop(0.684f, 0.530f, 0.597f), Shop(0.626f, 0.666f, 0.269f), Shop(0.954f, 0.740f, 0.317f)],
        Fronts = [Scenery(-9065, -10986, -0.24f, -0.97f, 1, 0.72f, 0.38f), Scenery(-6341, -10075, 0.97f, -0.24f, 1, 0.66f, 0.33f), Scenery(11184, 1958, 0.84f, 0.55f, 1, 0.78f, 0.44f), Scenery(8572, 3148, -0.55f, 0.84f, 1, 0.72f, 0.38f), Scenery(1056, 8486, -0.57f, -0.82f, 1, 0.66f, 0.33f), Scenery(3926, 8386, 0.82f, -0.57f, 1, 0.78f, 0.44f), Scenery(8402, -3576, -0.84f, 0.54f, 1, 0.72f, 0.38f), Scenery(8376, -6446, -0.54f, -0.84f, 1, 0.66f, 0.33f), Scenery(-7650, 1866, 0.33f, -0.94f, 1, 0.78f, 0.44f), Scenery(-5882, 4128, 0.94f, 0.33f, 1, 0.72f, 0.38f), new(new(-1300, 300), new(1, 0), new(1, 0.72f, 0.38f), false), new(new(-3900, -1100), new(0, -1), new(1, 0.58f, 0.52f), false), new(new(1300, -2700), new(-1, 0), new(0.92f, 0.7f, 0.72f), false), new(new(3900, -4100), new(0, -1), new(0.9f, 0.92f, 0.45f), false), new(new(3100, 2100), new(-1, 0), new(1, 0.76f, 0.38f), false)],
        FogLights = [new(new(-1210, 300, 250), new(1, 0.72f, 0.38f), 1050, new(1, 0)), new(new(-3900, -1190, 250), new(1, 0.58f, 0.52f), 1050, new(0, -1)), new(new(1210, -2700, 250), new(0.92f, 0.70f, 0.72f), 1050, new(-1, 0)), new(new(3900, -4190, 250), new(0.90f, 0.92f, 0.45f), 1050, new(0, -1)), new(new(3010, 2100, 250), new(1, 0.76f, 0.38f), 1050, new(-1, 0))],
    };
    // The sky of Fort Ouph is 28,216 wide, 15,144 high, its foot at -2,400. Three layers of cloud lie below the fort, about -1,150, -1,700 and -2,200.
    // The town's own picture of the sky is a sunset, with the sun low over the clouds; here it gets blue by day.
    public static readonly Town FortOuph = new(4, "Fort Ouph", new(0, 0), 27600, 15900, -2400, -0.04f, new(0.93f, 0.95f, 0.98f), 260, 2100, 9000,
        [(0.9f, 0.9f), (2.6f, 0.9f)])
    {
        Fires = -1.25f, Gate = new(0, 6600, -136), Turns = [(Look.Clear, 5), (Look.Wind, 3), (Look.Sunbeams, 3), (Look.Rain, 4), (Look.Fog, 1), (Look.CloudBank, 2), (Look.Snow, 2)], Cycle = true, SunSide = MathF.Atan2(-16000, 13600), SunColour = new(0.965f, 0.808f), AuroraSide = 1.57f, CloudSea = -900, ClearGlow = 0.28f,
        ByDay = new([new(-300, 0.88f, 0.94f, 1.28f), new(230, 0.68f, 1.06f, 1.83f), new(480, 0.52f, 0.90f, 1.92f), new(715, 0.40f, 0.76f, 1.94f), new(1000, 0.32f, 0.60f, 1.95f), new(1400, 0.24f, 0.48f, 1.85f)],
            Cloud: new(1.32f, 1.38f, 1.75f), Ground: new(1.04f, 1.04f, 1.12f), Extra: Vector3.One, Water: Vector3.One, OnPeople: new(1, 1.02f, 1.08f), SunOnPeople: new(1, 1.03f, 1.12f)),
        AtDusk = new([new(-300, 1.02f, 0.80f, 0.55f), new(230, 1.40f, 0.86f, 0.64f), new(480, 1.60f, 0.76f, 0.80f), new(715, 1.45f, 0.62f, 1.12f), new(1000, 1.05f, 0.50f, 1.30f), new(1400, 0.75f, 0.42f, 1.36f)],
            Cloud: new(1.60f, 0.95f, 0.72f), Ground: new(1.18f, 0.88f, 0.78f), Extra: Vector3.One, Water: Vector3.One, OnPeople: new(1.05f, 0.92f, 0.85f), SunOnPeople: new(1.05f, 0.80f, 0.55f)),
        Night = new([new(-300, 0.20f, 0.27f, 0.52f), new(230, 0.21f, 0.30f, 0.70f), new(480, 0.17f, 0.24f, 0.66f), new(715, 0.17f, 0.20f, 0.58f), new(1000, 0.16f, 0.17f, 0.52f), new(1400, 0.13f, 0.14f, 0.46f)],
            Cloud: new(0.28f, 0.37f, 0.70f), Ground: new(0.36f, 0.44f, 0.80f), Extra: new(0.42f, 0.46f, 0.66f), Water: new(0.40f, 0.52f, 0.80f), OnPeople: new(0.567f, 0.603f, 0.875f), SunOnPeople: new(0.378f, 0.489f, 0.767f)),
        // the shops, in the colours of their own lamps, each from the middle of its model
        Lamps = [Lit(-350, 0, 60, 1, 0.62f, 0.34f), Lit(0, -400, 0, 1, 0.45f, 0.95f), Lit(350, 0, 60, 0.42f, 0.95f, 1), Lit(0, -400, 0, 0.55f, 1, 0.45f), Lit(0, 900, 250, 1, 0.92f, 0.42f)],
        FogLights = [new(new(6070, 0, 130), new(1, 0.66f, 0.36f), 1050, new(-1, 0)), new(new(5100, 9070, 80), new(1, 0.52f, 0.88f), 1050, new(0, -1)), new(new(-6070, 0, 130), new(0.48f, 0.90f, 1), 1050, new(1, 0)), new(new(-5100, 9070, 80), new(0.60f, 1, 0.50f), 1050, new(0, -1)), new(new(0, 1340, 270), new(1, 0.86f, 0.42f), 1050, new(0, 1))],
    };
    // The sky of Mac Anu is 24,416 wide, 12,824 high, its foot at -664. The town is painted as at sunset, so dusk looks as Mac Anu always does, and by day
    // MacAnu.cs lays a blue sky over the clouds. The canals' water is at about -100. The clock tower stands at (0, -5100).
    public static readonly Town MacAnu = new(1, "Mac Anu", new(0, 0), 23900, 13350, -664, -0.02f, new(0.80f, 0.82f, 0.84f), 260, 7000, 2000,
        [(1.57f, 0.5f), (-1.57f, 0.5f)])
    {
        Gate = new(0, 6300, 600), Turns = [(Look.Clear, 10), (Look.Rain, 6), (Look.Fog, 4)], Cycle = true, SunSide = MathF.Atan2(-16000, -13600), SunColour = new(0.866f, 0.700f), RainbowSide = MathF.Atan2(16000, 13600), Canals = true, ShipLight = new(0, -415, 196),
        ByDay = new([new(-83, 0.95f, 1.30f, 1.95f), new(562, 0.90f, 1.30f, 1.95f), new(1109, 0.80f, 1.25f, 1.95f), new(1600, 0.70f, 1.20f, 1.95f)],
            Cloud: Vector3.One, Ground: new(1.28f, 1.36f, 1.50f), Extra: Vector3.One, Water: new(1.05f, 1.30f, 1.55f), OnPeople: new(1.05f, 1.08f, 1.15f), SunOnPeople: new(1, 1.08f, 1.25f)),
        AtDusk = new([new(-83, 1.10f, 1, 0.95f), new(562, 1.10f, 1, 0.95f), new(1109, 1.08f, 0.92f, 1.10f), new(1600, 0.95f, 0.85f, 1.25f)],
            Cloud: Vector3.One, Ground: new(1.08f, 0.96f, 0.90f), Extra: Vector3.One, Water: new(1.15f, 0.95f, 0.85f), OnPeople: Vector3.One, SunOnPeople: Vector3.One),
        Night = new([new(-83, 0.26f, 0.42f, 0.95f), new(562, 0.17f, 0.31f, 0.85f), new(1109, 0.14f, 0.24f, 0.75f), new(1600, 0.11f, 0.19f, 0.62f)],
            Cloud: Vector3.One, Ground: new(0.38f, 0.47f, 0.84f), Extra: Vector3.One, Water: new(0.50f, 0.65f, 1.20f), OnPeople: new(0.567f, 0.603f, 0.875f), SunOnPeople: new(0.378f, 0.489f, 0.767f)),
        Lamps =
        [
            // in the shops, in the colours of their own lamps, and the recorder
            new Lamp(new(2400, -2420, 240), 800, new(1.7f, 1.45f, 0.95f)), new Lamp(new(-2400, -2420, 240), 800, new(1.65f, 1.00f, 1.40f)), new Lamp(new(-2400, 2420, 240), 800, new(1.05f, 1.05f, 1.75f)), new Lamp(new(2400, 2420, 240), 800, new(1.10f, 1.60f, 1.05f)), new Lamp(new(-760, 3600, 480), 650, new(1.5f, 1.4f, 1.0f)),
            // over their doors
            new Lamp(new(2400, -1930, 440), 1050, new(1.25f, 0.88f, 0.45f)), new Lamp(new(-2400, -1930, 440), 1050, new(1.25f, 0.88f, 0.45f)), new Lamp(new(-2400, 1930, 440), 1050, new(1.25f, 0.88f, 0.45f)), new Lamp(new(2400, 1930, 440), 1050, new(1.25f, 0.88f, 0.45f)),
            // the lanterns on posts and walls
            new Lamp(new(1800, 940, 440), 950, new(1.25f, 0.85f, 0.42f)), new Lamp(new(-1800, 940, 440), 950, new(1.25f, 0.85f, 0.42f)), new Lamp(new(-1800, -940, 440), 950, new(1.25f, 0.85f, 0.42f)), new Lamp(new(1800, -940, 440), 950, new(1.25f, 0.85f, 0.42f)),
            new Lamp(new(-470, 3226, 760), 1050, new(1.25f, 0.85f, 0.42f)), new Lamp(new(470, 2175, 760), 1050, new(1.25f, 0.85f, 0.42f)), new Lamp(new(470, -2703, 760), 1050, new(1.25f, 0.85f, 0.42f)), new Lamp(new(-470, -4455, 760), 1050, new(1.25f, 0.85f, 0.42f)), new Lamp(new(1092, -5620, 760), 1050, new(1.25f, 0.85f, 0.42f)),
            new Lamp(new(-3540, -2100, 440), 950, new(1.25f, 0.85f, 0.42f)), new Lamp(new(-3540, -5100, 440), 950, new(1.25f, 0.85f, 0.42f)), new Lamp(new(-2400, -6840, 440), 950, new(1.25f, 0.85f, 0.42f)),
            // the big ones over the canals and at the tower
            new Lamp(new(1800, 0, 615), 1300, new(1.35f, 1.15f, 0.55f)), new Lamp(new(-1817, -13, 622), 1300, new(1.35f, 1.15f, 0.55f)), new Lamp(new(0, -5400, 1023), 1400, new(1.35f, 1.15f, 0.55f)),
            // the Chaos Gate
            new Lamp(new(0, 6300, 850), 1300, new(0.19f, 0.40f, 0.78f)),
        ],
        FogLights = [new(new(2400, -1960, 230), new(1, 0.82f, 0.50f), 950, new(0, 1)), new(new(-2400, -1960, 230), new(1, 0.62f, 0.86f), 950, new(0, 1)), new(new(-2400, 1960, 230), new(0.64f, 0.66f, 1), 950, new(0, -1)), new(new(2400, 1960, 230), new(0.68f, 1, 0.64f), 950, new(0, -1)), new(new(-760, 3560, 440), new(1, 0.88f, 0.58f), 800, default)],
    };
    // Mac Anu at Christmas. The client gives it a winter sky with clouds and mountains (its own colours for them count, see dev/tone.c), so by day hardly
    // anything changes here. The snowman stands at (-1, -5201) on ground that is 300 high, is 1,100 high, with nine chests in a ring around it.
    public static readonly Town MacAnuAtChristmas = MacAnu with
    {
        Festive = true, Turns = [(Look.Clear, 8), (Look.Snow, 6), (Look.Fog, 3), (Look.Blizzard, 3)], RainbowSide = null, AuroraSide = -MathF.PI / 2, Low = 0.11f,
        FogColour = new(0.66f, 0.73f, 0.83f), FogFrom = 450, FogTo = 8500, FogTop = 7000,
        ByDay = new([new(-83, 1, 1, 1), new(562, 1, 1, 1), new(1109, 1, 1, 1), new(1600, 1, 1, 1)],
            Cloud: Vector3.One, Ground: new(1.06f, 1.10f, 1.18f), Extra: Vector3.One, Water: new(0.95f, 1.10f, 1.30f), OnPeople: Vector3.One, SunOnPeople: Vector3.One),
        AtDusk = new([new(-83, 1.25f, 0.86f, 0.72f), new(562, 1.20f, 0.76f, 0.74f), new(1109, 0.95f, 0.68f, 0.80f), new(1600, 0.70f, 0.58f, 0.80f)],
            Cloud: new(1.15f, 0.80f, 0.74f), Ground: new(1.05f, 0.86f, 0.84f), Extra: new(1.10f, 0.84f, 0.84f), Water: new(1.05f, 0.88f, 0.86f), OnPeople: new(1.02f, 0.92f, 0.90f), SunOnPeople: new(1.05f, 0.85f, 0.70f)) { Snowman = new(1.05f, 0.88f, 0.86f) },
        Night = new([new(-83, 0.20f, 0.25f, 0.42f), new(562, 0.16f, 0.21f, 0.38f), new(1109, 0.13f, 0.17f, 0.36f), new(1600, 0.12f, 0.15f, 0.36f)],
            Cloud: new(0.20f, 0.24f, 0.40f), Ground: new(0.36f, 0.45f, 0.80f), Extra: new(0.26f, 0.33f, 0.56f), Water: new(0.50f, 0.64f, 1.15f), OnPeople: new(0.567f, 0.603f, 0.875f), SunOnPeople: new(0.378f, 0.489f, 0.767f)) { Gift = new(0.60f, 0.62f, 0.78f), Snowman = new(0.72f, 0.72f, 0.80f) },
        Lamps =
        [
            .. MacAnu.Lamps,
            // at the snowman's feet, so that it stands in a soft light of its own; the chests have none
            new Lamp(new(-300, -5000, 390), 620, new(0.34f, 0.29f, 0.21f)), new Lamp(new(300, -5000, 390), 620, new(0.34f, 0.29f, 0.21f)), new Lamp(new(-280, -5460, 390), 620, new(0.34f, 0.29f, 0.21f)), new Lamp(new(280, -5460, 390), 620, new(0.34f, 0.29f, 0.21f)),
        ],
    };
    // end of the lamps
    private static Lamp Lit(float x, float y, float z, float r, float g, float b) => new(new(x, y, z), 1000, new Vector3(r, g, b) * 1.7f);
    private static ShopFront Scenery(float x, float y, float outX, float outY, float r, float g, float b) => new(new(x, y), new(outX, outY), new(r, g, b), true);
    // Only the inside: the walls outside stay as dark as the night
    private static Lamp Shop(float r, float g, float b) => new(new(0, 0, 220), 900, new Vector3(r, g, b) * 1.8f, 232);

    public static readonly Town[] All = [Carmina, DunLoireag, FortOuph, MacAnu, Lia.Town, Slum.Town];
    public static Town? Of(int number, bool festive = false) => festive && number == MacAnu.Number ? MacAnuAtChristmas : Array.Find(All, t => t.Number == number);
}
