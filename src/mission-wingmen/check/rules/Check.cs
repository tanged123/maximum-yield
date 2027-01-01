// Flies simple simulated wingmen with the plugin's own sums: dotnet run --project src/mission-wingmen/check/rules
using System;
using MissionWingmen;

int failures = 0;
void That(bool ok, string what)
{
    Console.WriteLine((ok ? "ok    " : "FAIL  ") + what);
    if (!ok) failures++;
}

static float Apart((float x, float z) a, (float x, float z) b) => MathF.Sqrt((a.x - b.x) * (a.x - b.x) + (a.z - b.z) * (a.z - b.z));

var ahead = Station.Ahead((0, 0), (0, 20000), 3000);
That(ahead == (0, 3000), "a far objective: wingmen stay within the lead");
That(Station.Ahead((0, 0), (1000, 2000), 3000) == (1000f, 2000f), "a near one: they go to it");
That(Station.Ahead((5, 5), (5, 5), 3000) == (5f, 5f), "the player is at the objective");

// speed in m/s, how fast it can turn in degrees a second, and the circle it is told to fly
foreach (var (name, speed, turn, circle) in new[] { ("helicopter", 50f, 12f, 500f), ("jet", 230f, 7f, 3000f) })
    foreach (float playerSpeed in new[] { 0f, speed * 0.8f })
        foreach (bool clockwise in new[] { true, false })
        {
            (float x, float z) self = (circle * 8, -circle * 8), station = (0, 0), steer = station;
            float heading = 0, worst = 0, sharpest = 0;
            for (int second = 0; second < 1200; second++)
            {
                station.z += playerSpeed;
                steer = Station.Steer(self, station, circle, clockwise);
                float wanted = MathF.Atan2(steer.x - self.x, steer.z - self.z) * 180 / MathF.PI;
                float error = MathF.IEEERemainder(wanted - heading, 360);
                heading += Math.Clamp(error, -turn, turn);
                self.x += MathF.Sin(heading * MathF.PI / 180) * speed;
                self.z += MathF.Cos(heading * MathF.PI / 180) * speed;
                if (second < 800) continue;
                worst = MathF.Max(worst, Apart(self, station));
                sharpest = MathF.Max(sharpest, MathF.Abs(error));
            }
            string what = $"{name}, {(clockwise ? "clockwise" : "the other way")}, player at {playerSpeed:F0} m/s: at most {worst:F0} m from its station";
            That(worst < circle * 3f, what);
            if (playerSpeed == 0f) That(sharpest < 60f, $"  and circles without turning on the spot (at most {sharpest:F0} degrees off)");
        }

Console.WriteLine(failures == 0 ? "All checks passed" : failures + " checks FAILED");
return failures == 0 ? 0 : 1;
