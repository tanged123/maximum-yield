// Tests the plugin's rules without the game: dotnet run --project src/ace-tiers/check/rules
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using AceTiers;

static class Rules
{
    const int Tries = 2000;
    static readonly Random random = new Random(1);
    static readonly List<string> failures = new List<string>();

    static void Check(string what, bool good)
    {
        if (!good && !failures.Contains(what)) failures.Add(what);
    }

    static Option Missile(string name, int rounds, float price, bool radar = true) =>
        new Option { Name = name, Rounds = rounds, Price = price, AirMissile = true, Radar = radar, AntiAir = true };

    static Option Super(string name) => new Option { Name = name, Rounds = 1, AntiAir = true };

    static Station Carries(params Option[] options)
    {
        var station = new Station();
        station.Options.AddRange(options);
        return station;
    }

    static WeaponLimits Limits(int missiles, bool best = false, float price = float.PositiveInfinity, string never = "", string super = "")
    {
        var limits = new WeaponLimits { MostMissiles = missiles, Best = best, HighestPrice = price };
        limits.Never.UnionWith(never.Split(',', StringSplitOptions.RemoveEmptyEntries));
        limits.Super.UnionWith(super.Split(',', StringSplitOptions.RemoveEmptyEntries));
        return limits;
    }

    static void Tiers()
    {
        foreach (int[] odds in SquadronRules.Odds) Check("the odds add up to 100", odds.Sum() == 100);
        double Share(int launched, int tier) => Enumerable.Range(0, 100).Count(roll => SquadronRules.RollTier(launched, 3, roll) == tier) / 100.0;
        Check("no boss first", Share(0, 3) == 0 && SquadronRules.HighestTier(0) == 2);
        Check("bosses from the second squadron on", Share(1, 3) == 0.15 && SquadronRules.HighestTier(1) == 3);
        Check("late squadrons are never tier 1", Share(3, 1) == 0 && Share(50, 1) == 0 && Share(50, 3) == 0.6);
        Check("the mod's own highest tier holds", Enumerable.Range(0, 100).All(roll => SquadronRules.RollTier(9, 1, roll) == 1));
    }

    static void Named()
    {
        Check("generated squadrons are armed by their own tier", SquadronRules.WeaponTier(1, 2, false, false) == 1);
        Check("our squadrons are bosses in any jet", SquadronRules.WeaponTier(3, 1, true, true) == 3);
        Check("other hand-made ones are armed by their jet", SquadronRules.WeaponTier(3, 1, true, false) == 1);
        Check("the leader is a boss, a wingman is not", SquadronRules.Boss(true, 0) && SquadronRules.Boss(true, 5) && !SquadronRules.Boss(false, 0) && !SquadronRules.Boss(false, 5));
        Check("both of a named pair are", SquadronRules.Boss(false, 2));
    }

    static void Jets()
    {
        var jets = new[] { "a", "b", "c", "d", "e", "f" };
        var recent = new List<string>();
        for (int i = 0; i < Tries; i++)
        {
            string jet = SquadronRules.PickJet(jets, recent, random);
            Check("a jet does not come back within four squadrons", !recent.Contains(jet));
            recent.Add(jet);
            if (recent.Count > 4) recent.RemoveAt(0);
        }
        Check("when all were flown lately, the oldest returns", SquadronRules.PickJet(new[] { "a", "b" }, new[] { "b", "a" }, random) == "b");
        Check("no jets, no pick", SquadronRules.PickJet(new string[0], recent, random) == null);
    }

    static void Weapons()
    {
        for (int i = 0; i < Tries; i++)
        {
            Station Wing() => Carries(Missile("cheap", 2, 0.5f), Missile("cheap", 4, 0.5f), Missile("good", 2, 2f), Missile("best", 4, 4f), Missile("heat", 2, 0.3f, radar: false));
            Option[] low = WeaponRules.Load(new[] { Wing(), Wing(), Wing(), Wing() }, Limits(6, price: 3f, never: "good"), random);
            Check("tier 1 keeps to its price", low.All(option => option == null || option.Price <= 3f));
            Check("tier 1 leaves out what is held back", low.All(option => option == null || option.Name != "good"));
            Check("the number of missiles is limited", low.Sum(option => option?.Rounds ?? 0) <= 6);
            Check("both kinds of seeker", low.Any(option => option?.Radar == true) && low.Any(option => option?.Radar == false));

            Option[] high = WeaponRules.Load(new[] { Wing(), Wing(), Wing() }, Limits(20, best: true), random);
            Check("higher tiers take the strongest", high.Where(option => option.Radar).All(option => option.Name != "cheap"));

            Station Bay() => Carries(Super("laser"), Super("railgun"), Missile("best", 2, 4f));
            Option[] boss = WeaponRules.Load(new[] { Bay(), Bay(), Bay(), Bay(), Bay() }, Limits(20, best: true, super: "laser,railgun"), random);
            Check("a boss brings different super weapons", boss.Count(o => o.Name == "laser") == 2 && boss.Count(o => o.Name == "railgun") == 2 && boss.Count(o => o.Name == "best") == 1);
            Option[] wingman = WeaponRules.Load(new[] { Bay(), Bay() }, Limits(20, best: true, never: "laser,railgun"), random);
            Check("a wingman does not", wingman.All(o => o.Name == "best"));

            Station whole = Carries(Super("railgun"), Missile("best", 2, 4f)), front = Carries(Missile("best", 2, 4f));
            whole.Excludes.Add(1);
            Option[] bays = WeaponRules.Load(new[] { whole, front }, Limits(20, super: "railgun"), random);
            Check("a blocked bay stays empty", bays[0].Name == "railgun" && bays[1] == null);
            Option[] turned = WeaponRules.Load(new[] { front, front, whole }, Limits(20), random);
            Check("a bay that blocks another stays empty", turned[2] == null || turned[1] == null);

            Station right = Wing();
            right.MirrorsPrevious = true;
            Option[] pair = WeaponRules.Load(new[] { Wing(), right }, Limits(20), random);
            Check("both sides carry the same", pair[0].Name == pair[1].Name && pair[0].Rounds == pair[1].Rounds);
        }
        var gun = new Option { Name = "gun", Rounds = 500, Gun = true, AntiAir = true };
        Check("the gun is loaded", WeaponRules.Load(new[] { Carries(gun), Carries(Missile("cheap", 2, 1f)) }, Limits(6), random)[0] == gun);
        Check("nothing to fight with", WeaponRules.Load(new[] { Carries(), Carries(new Option { Name = "bomb" }) }, Limits(6), random) == null);
    }

    static void Paint()
    {
        Thread Of(int rgb) => new Thread((rgb >> 16) / 255f, (rgb >> 8 & 255) / 255f, (rgb & 255) / 255f);
        Thread[] woodland = { Of(0x4a6a43), Of(0x25331f), Of(0x7d7a4a) }, desert = { Of(0xc2a374), Of(0x7f6040), Of(0xe0cfa6) }, grey = { Of(0x5f6874), Of(0x30363e), Of(0x8d97a1) };
        var all = new[] { woodland, desert, grey };
        float Far(Thread a, Thread b) => Math.Abs(a.R - b.R) + Math.Abs(a.G - b.G) + Math.Abs(a.B - b.B);
        JetColours Match(int squadron, Thread[] camouflage, bool quiet = false)
        {
            var jet = new JetColours { Base = camouflage.Length > 0 ? camouflage[0] : Of(0x9aa3ab), Belly = Of(0x9aa3ab), Camouflage = camouflage };
            jet.Match(PatchThreads.For(Of(squadron), "lightOnColour"), quiet, all, 3);
            return jet;
        }

        JetColours green = Match(0x56d941, woodland), red = Match(0xd94141, woodland);
        Check("a camouflage that goes with the patch stays", green.Camouflage.Zip(woodland, Far).All(far => far < 0.15f));
        Check("one that clashes makes way for another of the mod's", all.Skip(1).Any(other => red.Camouflage.Zip(other, Far).All(far => far < 0.2f)));
        Check("a camouflage keeps its number of tones", Match(0xd94141, woodland.Take(2).ToArray()).Camouflage.Length == 2);
        Check("plain grey stays nearly grey", Far(Match(0xd94181, new Thread[0]).Base, Of(0x9aa3ab)) < 0.1f);
        foreach (int squadron in new[] { 0xd94141, 0x56d941, 0xd6d941, 0x7241d9, 0x1a1f3d, 0xe6e0cc })
            foreach (Thread[] camouflage in all)
            {
                JetColours jet = Match(squadron, camouflage);
                Check($"{squadron:x6}: bands stand out from the paint, and their edge from them", Math.Abs(jet.Accent.Light - jet.Base.Light) >= 0.1f && Math.Abs(jet.Accent2.Light - jet.Accent.Light) >= 0.15f);
                Check("a quiet livery has fainter bands", Math.Abs(Match(squadron, camouflage, true).Accent.Light - jet.Base.Light) < Math.Abs(jet.Accent.Light - jet.Base.Light));
            }

        // The figure is a disc again, on every ground from black to white.
        const int size = 128;
        var figure = new float[size * size];
        for (int i = 0; i < figure.Length; i++) figure[i] = Math.Pow(i % size - 64, 2) + Math.Pow(i / size - 64, 2) < 40 * 40 ? 1f : 0f;
        for (float light = 0f; light <= 1f; light += 0.1f)
        {
            var ground = new Thread(light, light, light);
            PatchThreads patch = PatchThreads.For(Of(0xd6d941), "darkOnLight");
            var (main, second, line) = Marking.On(ground, patch);
            Check("the figure or the line round it stands out", Math.Max(Math.Abs(main.Light - light), Math.Abs(line.Light - light)) > 0.2f && Math.Abs(main.Light - line.Light) > 0.2f);
            Check("the second colour stands out from the figure", Math.Abs(main.Light - second.Light) > 0.08f);
        }
        byte[] painted = Marking.Paint(figure, new float[figure.Length], size, Of(0x5f6874), PatchThreads.For(Of(0xd94141), "lightOnDark"));
        int covered = Enumerable.Range(0, figure.Length).Count(i => painted[i * 4 + 3] > 127), disc = figure.Count(cover => cover > 0);
        Check("no cloth round the figure", painted[3] == 0);
        Check("a few chips, not many", covered > disc * 0.93f && covered < disc * 1.12f);
    }

    static void Emblems()
    {
        PatchLetters[] fonts;
        using (Stream packed = typeof(Rules).Assembly.GetManifestResourceStream("patch-letters.bin.gz")) fonts = PatchLetters.Read(packed);
        PatchLetters letters = fonts[0];
        Check("a name loses its accents", letters.Sewable("Étoile d'Or") == "ETOILE D'OR");
        Check("a sign that the font lacks becomes one space", letters.Sewable("Red (( Team)") == "RED TEAM");
        Check("a name in other letters is left out", letters.Sewable("Крылья") == "" && letters.Sewable(null) == "");
        const string all = "ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789'-.&";
        Check("every font has every letter", fonts.All(font => font.Sewable(all) == all));
        Check("every letter has a body and ends inside its picture", fonts.All(font => all.All(letter =>
        {
            PatchLetters.Line line = font.Set(letter.ToString(), 0);
            bool Clear(int at) => line.Pixels[at] < 128;
            return line.Pixels.Any(pixel => pixel > 128) && Enumerable.Range(0, line.Wide).All(x => Clear(x) && Clear(line.Pixels.Length - 1 - x))
                && Enumerable.Range(0, line.Rows).All(y => Clear(y * line.Wide) && Clear((y + 1) * line.Wide - 1));
        })));
        Check("a name keeps its font", PatchLetters.For("Night Heron", fonts) == PatchLetters.For("Night Heron", fonts) && PatchLetters.For(null, fonts) != null);
        int[] shares = fonts.Select(font => Enumerable.Range(0, 800).Count(i => PatchLetters.For($"Squadron {i}", fonts) == font)).ToArray();
        Check("the fonts take turns", fonts.Length > 5 && shares.All(share => share > 400 / fonts.Length && share < 1600 / fonts.Length));

        // A disc as the figure, with a bar in the second colour.
        const int size = 256;
        var figure = new float[size * size];
        var second = new float[size * size];
        for (int i = 0; i < figure.Length; i++)
        {
            int x = i % size - size / 2, y = i / size - size / 2;
            if (x * x + y * y < 80 * 80) (Math.Abs(y) < 12 ? second : figure)[i] = 1f;
        }
        var sewer = new PatchSewer(fonts);
        foreach (PatchShape shape in Enum.GetValues(typeof(PatchShape)))
            foreach (string scheme in new[] { "lightOnColour", "colourOnDark", "darkOnLight", "lightOnDark" })
            {
                byte[] Sew(string name) => sewer.Sew(figure, second, size, PatchThreads.For(new Thread(0.1f, 0.12f, 0.24f), scheme), shape, PatchDevice.Star, name);
                byte[] patch = Sew("A Name");
                int Alpha(int x, int y) => patch[(y * size + x) * 4 + 3];
                Check($"{shape}: the corners are clear and the middle is not", Alpha(0, 0) == 0 && Alpha(size - 1, size - 1) == 0 && Alpha(size / 2, size / 2) == 255);
                Check($"{shape}: the name is on it", !patch.SequenceEqual(Sew("B Name")));
                Check($"{shape}: a squadron without a readable name has a patch too", Sew("").Length == patch.Length);
                Check($"{shape}: a very long name fits", Sew(new string('W', 90)).Length == patch.Length);
                PatchThreads threads = PatchThreads.For(new Thread(0.1f, 0.12f, 0.24f), scheme);
                Check($"{scheme}: the figure stands out from its cloth", Math.Abs(threads.Figure.Light - threads.Cloth.Light) > 0.2f);
            }
    }

    static void Asks()
    {
        MissionAsk enemy = MissionAsk.Read("Aces: Harbour Watch"), ally = MissionAsk.Read("Allied aces: Lamplighters"), down = MissionAsk.Read("Ace down: Archer 1"), left = MissionAsk.Read("Aces left: Harbour Watch 2");
        Check("a mission calls a squadron", enemy.Kind == MissionAskKind.Enemy && enemy.Who == "Harbour Watch");
        Check("a mission calls friends", ally.Kind == MissionAskKind.Ally && ally.Who == "Lamplighters");
        Check("a mission waits for one pilot", down.Kind == MissionAskKind.PilotDown && down.Who == "Archer 1");
        Check("a mission waits until few are left", left.Kind == MissionAskKind.Left && left.Who == "Harbour Watch" && left.Left == 2);
        Check("ordinary objectives ask for nothing", new[] { null, "", "Aces", "Aces: ", "aces: Archer", "Defeat Aces: Archer", "Aces left: Archer", "Aces left: Archer -1" }.All(name => MissionAsk.Read(name) == null));
    }

    /// <summary>
    /// A model jet at sea level is asked for 5 g. Its controls turn it by `power` degrees a second squared at 220 m/s and full stick,
    /// more with the square of the speed; the stick reaches them a step late and they need time to move, as in the game.
    /// </summary>
    /// <returns>The highest g, how far it fell back from its highest, and the average of the last two seconds.</returns>
    /// <param name="steer">Stick for the rate asked for and the rate flown, both in radians a second, nose up positive.</param>
    static (float Most, float Drop, float Settled) Pull(float power, float speed, Func<float, float, float> steer)
    {
        const float seconds = 1f / 60f, stability = 10f, damping = 1.75f, servo = 5f;
        const int parts = 4, steps = 240;
        float pressure = speed * speed * 1.2f / 48400f, gPerDegree = 1.5f * (speed / 460f) * (speed / 460f);
        float ask = 5f * SteadyPull.Gravity / speed, angle = 0.45f, rate = 0f, surface = stability * angle / power, stick = surface;
        float most = 0f, drop = 0f, settled = 0f;
        for (int step = 0; step < steps; step++)
        {
            float next = steer(ask, rate / SteadyPull.Degrees);
            for (int part = 0; part < parts; part++)
            {
                const float time = seconds / parts;
                surface += SteadyPull.Clamp(stick - surface, -servo * time, servo * time);
                rate += time * pressure * (power * surface - stability * angle - damping * rate * 220f / speed);
                angle += time * (rate - gPerDegree * angle * SteadyPull.Gravity / speed * SteadyPull.Degrees);
            }
            stick = next;
            float g = gPerDegree * angle;
            most = Math.Max(most, g);
            drop = Math.Max(drop, most - g);
            if (step >= steps / 2) settled += g / (steps / 2);
        }
        return (most, drop, settled);
    }

    static void Pulls()
    {
        foreach (float speed in new[] { 240f, 300f, 400f, 460f, 520f })
            foreach (float power in new[] { 300f, 600f, 1000f, 1700f, 2400f })
            {
                float trim = 0f;
                var flown = Pull(power, speed, (ask, rate) => SteadyPull.Step(ref trim, ask - rate, speed, 1f / 60f));
                string jet = $"controls of {power} at {speed * 3.6f:0} km/h";
                Check($"{jet}: never more than asked for", flown.Most < 5.3f);
                Check($"{jet}: no swinging", flown.Drop < 0.5f);
                Check($"{jet}: pulls what was asked for", flown.Settled > 3.6f);
            }
        // NO Aces High's own way, so that the model stays one in which the fault can be seen.
        var before = Pull(1700f, 460f, (ask, rate) => SteadyPull.Clamp(3f * 0.35f * (ask - rate), -1f, 1f));
        Check("the model shakes a superplane that is steered as before", before.Most > 15f && before.Drop > 15f);

        Check("slow manoeuvres are left alone", SteadyPull.Takeover(200f) == 0f && SteadyPull.Takeover(170f) == 0f);
        Check("fast ones are not", SteadyPull.Takeover(240f) == 1f && SteadyPull.Takeover(530f) == 1f);

        var computer = new ComputerLimits(13f, 5f, 49f, 260f, 22f);
        float five = 5f * SteadyPull.Gravity / 460f * SteadyPull.Degrees;
        Check("5 g of 13 are 5/13 of the stick, nose up", Math.Abs(computer.PitchStick(-five, 460f) + 5f / 13f) < 0.001f);
        Check("nose down has its own limit", computer.PitchStick(five, 460f) > 0.999f);
        Check("a slow jet is limited by its turn rate", Math.Abs(computer.PitchStick(-24.5f, 100f) + 0.5f) < 0.001f);
        Check("roll goes the other way round", computer.RollStick(100f, 460f, 1.2f) < 0f && computer.RollStick(-100f, 460f, 1.2f) > 0f);
        Check("no stick past its end", computer.RollStick(-900f, 460f, 1.2f) == 1f && computer.YawStick(-900f, 460f, 1.2f) == -1f);
    }

    static void Places()
    {
        var none = new List<KeepClear>();
        foreach ((float x, float z) in new[] { (41f, 41f), (82f, 41f), (51f, 51f), (80f, 80f), (150f, 150f), (12f, 12f) })
        {
            var half = new Spot(x * 1000f, z * 1000f);
            Spot inside = EntryPoint.Inside(half);
            string map = $"map of {2 * x:0} x {2 * z:0} km";
            float worst = float.MaxValue;
            bool within = true;
            foreach (float far in new[] { 0f, 0.5f, 0.95f, 1.2f, 3f, 10f })
                for (int around = 0; around < 360; around += 15)
                    for (int from = 0; from < 360; from += 30)
                    {
                        double a = around * Math.PI / 180d, b = from * Math.PI / 180d;
                        var player = new Spot(far * half.X * (float)Math.Sin(a), far * half.Z * (float)Math.Cos(a));
                        var planned = new Spot(player.X + 60000f * (float)Math.Sin(b), player.Z + 60000f * (float)Math.Cos(b));
                        Spot spot = EntryPoint.Choose(player, planned, half, new[] { new KeepClear(player, EntryPoint.Fair) });
                        within &= EntryPoint.Within(spot, inside);
                        worst = Math.Min(worst, spot.To(player));
                    }
            Check($"{map}: always inside", within);
            Check($"{map}: a fair distance, {worst:0} m", worst >= Math.Min(EntryPoint.Fair, inside.X) - 1500f);
        }

        var small = new Spot(41000f, 41000f);
        var middle = new Spot(0f, 0f);
        Spot kept = EntryPoint.Choose(middle, new Spot(30000f, -20000f), small, none);
        Check("a place inside the map is kept", kept.X == 30000f && kept.Z == -20000f);
        Spot east = EntryPoint.Choose(middle, new Spot(60000f, 0f), small, none);
        Check("they come from the side they were meant to", east.X > 30000f);
        Spot facing = EntryPoint.Choose(new Spot(0f, 300000f), new Spot(0f, 360000f), small, none);
        Check("a player far outside gets the edge facing them", facing.Z > 35000f && Math.Abs(facing.X) < 3000f);
        Spot clear = EntryPoint.Choose(middle, new Spot(60000f, 0f), small, new[] { new KeepClear(new Spot(36000f, 0f), 15000f) });
        Check("not over the other side's defences", clear.To(new Spot(36000f, 0f)) >= 15000f && EntryPoint.Within(clear, EntryPoint.Inside(small)));
        Spot helicopter = EntryPoint.Choose(new Spot(38000f, 0f), new Spot(50000f, 0f), small, new[] { new KeepClear(new Spot(38000f, 0f), 12000f) });
        Check("helicopters stay near", Math.Abs(helicopter.To(new Spot(38000f, 0f)) - 12000f) < 1500f);
    }

    static void AtTheBorder()
    {
        var half = new Spot(41000f, 41000f);
        Func<float, float, Spot> km = (x, z) => new Spot(x * 1000f, z * 1000f);
        Check("nobody turns back inside the map", !BorderRule.TurnBack(km(30, 0), km(-30, 0), half, false));
        Check("a fight just past the border goes on", !BorderRule.TurnBack(km(45, 0), km(49, 0), half, false));
        Check("somebody close outside is shot at", !BorderRule.TurnBack(km(35, 0), km(65, 0), half, false));
        Check("somebody far outside is not followed", BorderRule.TurnBack(km(35, 0), km(75, 0), half, false));
        Check("nor from across the map", BorderRule.TurnBack(km(-35, 0), km(60, 0), half, false));
        Check("an ace too far out turns back", BorderRule.TurnBack(km(52, 0), km(70, 0), half, false));
        Check("not in the middle of a dogfight", !BorderRule.TurnBack(km(52, 0), km(56, 0), half, false));
        Check("which ends at twice the room", BorderRule.TurnBack(km(62, 0), km(63, 0), half, false));
        Check("one that turned back comes all the way in", BorderRule.TurnBack(km(43, 0), km(60, 0), half, true) && !BorderRule.TurnBack(km(40, 0), km(60, 0), half, true));
        Check("unless somebody follows it", !BorderRule.TurnBack(km(43, 0), km(48, 0), half, true));
        Check("they attack when somebody comes back", !BorderRule.TurnBack(km(0, 0), km(48, 0), half, true));
        Check("but don't dither at the limit", BorderRule.TurnBack(km(0, 0), km(50, 0), half, true) && !BorderRule.TurnBack(km(0, 0), km(50, 0), half, false));
        Check("an ace that hunts nobody only stays near", !BorderRule.TurnBack(km(50, 0), null, half, false) && BorderRule.TurnBack(km(52, 0), null, half, false));

        // A target that runs straight out for good: the ace never gets further than the room allows, and ends up waiting.
        float ace = 0f, target = 20000f, furthest = 0f;
        bool back = false;
        for (int second = 0; second < 1200; second++)
        {
            target += 1000f;
            back = BorderRule.TurnBack(new Spot(ace, 0f), new Spot(target, 0f), half, back);
            ace += back ? (ace > 29000f ? -500f : 0f) : 500f;
            furthest = Math.Max(furthest, ace);
        }
        Check($"nobody is led away, {furthest:0} m", back && furthest <= half.X + BorderRule.Room + 500f);

        foreach ((float x, float z) in new[] { (12f, 12f), (41f, 41f), (82f, 41f), (150f, 150f) })
        {
            Spot map = km(x, z), middle = BorderRule.WaitAt(km(0, 10 * z), map, new List<KeepClear>());
            Check($"map of {2 * x:0} x {2 * z:0} km: they wait inside, facing the target", middle.Z > 0f && Math.Abs(middle.X) < 3000f &&
                middle.Z + Math.Min(BorderRule.Circle, z * 250f) <= map.Z);
        }
        Spot ships = km(29, 0);
        Check("not over the other side's ships", BorderRule.WaitAt(km(200, 0), half, new[] { new KeepClear(ships, 30000f) }).To(ships) >= 29000f);
    }

    static void DroneCarriers()
    {
        foreach (float size in new[] { 41f, 60f })
        {
            var half = new Spot(size * 1000f, size * 1000f);
            Spot inside = EntryPoint.Inside(half, MothershipRules.Circle);
            for (int i = 0; i < Tries; i++)
            {
                Func<float> any = () => (float)(random.NextDouble() * 2d - 1d) * half.X;
                Spot target = new Spot(any(), any()), from = new Spot(any(), any()), station = MothershipRules.Station(target, from, half);
                Check($"map of {2 * size:0} km: their circle is inside", EntryPoint.Within(station, inside));
                Check($"map of {2 * size:0} km: clear of the target", station.To(target) > MothershipRules.Circle * 2f);
            }
        }
        var middle = new Spot(0f, 0f);
        Check("they stay on the side they came from", MothershipRules.Station(new Spot(-20000f, 0f), new Spot(30000f, 0f), new Spot(41000f, 41000f)).X > 10000f);
        Check("a small map has room too", EntryPoint.Within(MothershipRules.Station(middle, middle, new Spot(12000f, 12000f)), new Spot(12000f, 12000f)));
        Check("heights of their own", Enumerable.Range(0, 4).Select(place => MothershipRules.Height(300f, 4000f, place)).Distinct().Count() == 4);
        Check("above the mountains", MothershipRules.Height(4000f, 3000f, 0) >= 6000f);
        for (int ships = 1; ships <= 4; ships++)
            for (int most = 4; most <= 32; most++)
                Check("their drones add up to the limit", Enumerable.Range(0, ships).Sum(place => MothershipRules.Share(most, ships, place)) == most);
        Check("no mothership, no drones", MothershipRules.Share(24, 0, 0) == 0);
        Check("fewer on a slow computer", MothershipRules.Limit(24, 0.05f) == 12 && MothershipRules.Limit(8, 0.05f) == 8 && MothershipRules.Limit(24, 0.01f) == 24);
        var swarm = new HashSet<int>();
        Check("only some go for one target", Enumerable.Range(0, 24).Count(drone => MothershipRules.Joins(swarm, drone)) == MothershipRules.Swarm);
        Check("and the same ones again", Enumerable.Range(0, 24).Where(drone => MothershipRules.Joins(swarm, drone)).SequenceEqual(Enumerable.Range(0, MothershipRules.Swarm)));
    }

    static int Main()
    {
        DroneCarriers();
        Places();
        AtTheBorder();
        Pulls();
        Tiers();
        Named();
        Jets();
        Weapons();
        Emblems();
        Paint();
        Asks();
        foreach (string failure in failures) Console.WriteLine("FAILED: " + failure);
        if (failures.Count == 0) Console.WriteLine("Ace Tiers rules: all checks passed.");
        return failures.Count == 0 ? 0 : 1;
    }
}
