// Checks the strength of chaff with the plugin's own sums: dotnet run --project src/chaff/check/rules
using System;
using System.Linq;
using Chaff;

const float WeakestEcm = 7f; // the MiG-21's. The other jets that carry chaff have 8 to 10.
int failures = 0;
void That(bool ok, string what)
{
    Console.WriteLine((ok ? "ok    " : "FAIL  ") + what);
    if (!ok) failures++;
}

// A pilot who holds the button: a pair every interval. The list is as long as the plugin's memory of an aircraft.
float[] Held(float now) => Enumerable.Range(0, 100).Select(i => i / 2 * Rules.Interval).Where(t => t <= now).TakeLast(Rules.FullCloud).ToArray();

That(Rules.Strength("SARH") < WeakestEcm, "chaff is weaker than every ECM, even against old missiles");
That(Rules.Strength("ARH") < Rules.Strength("SARH") / 2f, "modern missiles see through most of it");
That(Rules.Strength("IR") == 0f && Rules.Strength("ARM") == 0f, "it does nothing against any other missile");
That(Rules.Weakening("SARH", Array.Empty<float>(), 10f) == 0f, "without chaff nothing changes");
That(Rules.Weakening("SARH", new[] { 9f, 9f }, 10f) == Rules.AgainstOld / 2f, "one pair does half");
That(Rules.Weakening("SARH", Enumerable.Repeat(9f, 40).ToArray(), 10f) == Rules.AgainstOld, "no amount of bundles does more than a full cloud");
That(Rules.Weakening("SARH", Enumerable.Repeat(9f, 4).ToArray(), 9f + Rules.Lasts) == 0f, "the cloud falls behind");
That(Rules.Weakening("SARH", Enumerable.Repeat(900f, 4).ToArray(), 1f) == 0f, "bundles of the mission before don't count");
That(new[] { 1f, 2.3f, 4.9f, 7f }.All(now => Rules.Weakening("SARH", Held(now), now) == Rules.AgainstOld), "whoever holds the button keeps a full cloud");

Console.WriteLine(failures == 0 ? "All checks passed" : failures + " checks FAILED");
return failures == 0 ? 0 : 1;
