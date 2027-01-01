using System;
using System.Collections.Generic;

namespace RadioDirector.Battlefield
{
    public enum Kind { Aircraft, Ship, Vehicle, Building }

    /// <summary>One loss, seen from the listener's side.</summary>
    public struct Loss
    {
        public float Time, Value;
        public Kind Kind;
        /// <summary>The unit that was lost belonged to the listener's side.</summary>
        public bool Ours;
        public bool ByPlayer, WasPlayer, WasAce;
        /// <summary>Nobody was aboard, so nobody mourns or looks for a parachute. It counts as a loss all the same.</summary>
        public bool WasDrone;
    }

    /// <summary>
    /// What a battle feels like to the people in it: how well the player is doing, and which side is winning.
    /// Knows nothing of the game, so it can be tested outside it. Each call returns the names of the events that
    /// just became true, most important first; whether anybody says something about them is the director's choice.
    /// </summary>
    public sealed class Battle
    {
        /// <summary>Losses older than this no longer say which way the battle is going, in seconds.</summary>
        public const float Window = 300f;
        /// <summary>One side must lose this many times what the other does before anybody calls it.</summary>
        public const float Tilt = 2.2f;
        /// <summary>Losses in the window needed before anybody calls it, both sides together.</summary>
        public const int Enough = 8;
        /// <summary>A verdict stands at least this long, in seconds.</summary>
        public const float Settle = 150f;

        private static readonly (float points, string name)[] Steps = { (3f, "player.streak3"), (6f, "player.streak6"), (10f, "player.streak10") };

        private readonly Queue<Loss> recent = new Queue<Loss>();
        private float points, judgedAt = float.NegativeInfinity;
        private int step;
        private bool begun;

        /// <summary>1 while the listener's side is winning, -1 while it is losing, 0 while it is open.</summary>
        public int Verdict { get; private set; }

        /// <summary>The player's kills since they last took off, small targets counting for less.</summary>
        public float Points => points;

        public void Reset()
        {
            recent.Clear();
            points = 0f;
            judgedAt = float.NegativeInfinity;
            step = 0;
            begun = false;
            Verdict = 0;
        }

        /// <summary>
        /// What a kill counts for the player's streak. One bomb can take a whole column, so a vehicle is worth a
        /// third of an aircraft and a building nothing.
        /// </summary>
        public static float PointsFor(Kind kind)
        {
            switch (kind)
            {
                case Kind.Aircraft: return 1f;
                case Kind.Ship: return 2f;
                case Kind.Vehicle: return 1f / 3f;
                default: return 0f;
            }
        }

        public List<string> Add(Loss loss)
        {
            var events = new List<string>();
            if (loss.WasPlayer)
            {
                if (!loss.WasDrone) events.Add("player.down");
                if (step > 0) events.Add("enemy.playerdown"); // they only cheer over somebody they had noticed
                points = 0f;
                step = 0;
            }
            else if (loss.ByPlayer && !loss.Ours) PlayerKill(loss, events);
            if (!loss.WasPlayer)
            {
                if (loss.Kind == Kind.Ship) events.Add(loss.Ours ? "ship.lost" : loss.ByPlayer ? "enemy.ship" : "ship.sunk");
                if (loss.Kind == Kind.Aircraft && !loss.WasAce && !loss.WasDrone) events.Add(loss.Ours ? "ally.down" : "enemy.down");
            }
            if (!begun && loss.Kind != Kind.Building && !loss.Ours)
            {
                begun = true;
                events.Add("first.kill");
            }
            recent.Enqueue(loss);
            Judge(loss.Time, events);
            return events;
        }

        private void PlayerKill(Loss loss, List<string> events)
        {
            if (loss.WasAce) events.Add("player.ace");
            if (loss.Kind == Kind.Ship) events.Add("player.ship");
            points += PointsFor(loss.Kind);
            int reached = step;
            while (reached < Steps.Length && points >= Steps[reached].points - 0.01f) reached++;
            if (reached == step) return;
            step = reached;
            string name = Steps[step - 1].name;
            events.Add(name);
            events.Add(name.Replace("player.", "enemy."));
        }

        private void Judge(float now, List<string> events)
        {
            while (recent.Count > 0 && now - recent.Peek().Time > Window) recent.Dequeue();
            if (recent.Count < Enough || now - judgedAt < Settle) return;
            float ours = 0f, theirs = 0f;
            foreach (Loss l in recent)
            {
                // The square root is how the game scores a kill: one lost carrier must not outweigh a whole army.
                float worth = (float)Math.Sqrt(Math.Max(0f, l.Value));
                if (l.Ours) ours += worth; else theirs += worth;
            }
            int verdict = theirs > ours * Tilt ? 1 : ours > theirs * Tilt ? -1 : 0;
            if (verdict == Verdict) return;
            int before = Verdict;
            Verdict = verdict;
            judgedAt = now;
            if (before < 0) events.Add("turn.back"); // out of a losing battle, even or better
            else if (verdict > 0) { events.Add("turn.win"); events.Add("enemy.losing"); }
            else if (verdict < 0) { events.Add("turn.lose"); events.Add("enemy.winning"); }
        }
    }
}
