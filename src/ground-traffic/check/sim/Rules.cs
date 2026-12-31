using System;
using System.Collections.Generic;

namespace GroundTraffic.Simulation;

/// <summary>The controller's rules one at a time, with a few aircraft that stand or roll where the check puts them.</summary>
internal static class Rules
{
    private static bool passed = true;

    internal static bool Check()
    {
        Following();
        Meeting();
        Runway();
        Landing();
        Parked();
        Vehicles();
        Launches();
        return passed;
    }

    private static void That(bool ok, string what)
    {
        Console.WriteLine((ok ? "ok    " : "FAIL  ") + what);
        passed &= ok;
    }

    private static readonly Strip Main = new(new Point(0, 0), new Point(0, 2000), 50);

    private static Mover Jet(int id, Point at, Point to, float speed = 0f)
    {
        var mover = new Mover(id) { Position = at, Heading = (to - at).Unit, Speed = speed, HalfLength = 8f, HalfWidth = 5.5f, Phase = Phase.Outbound, Runway = Main };
        mover.Route.Add(to);
        return mover;
    }

    private static Controller Field(params Mover[] movers)
    {
        var controller = new Controller(new List<Strip> { Main });
        controller.Movers.AddRange(movers);
        controller.Step(0.2f);
        return controller;
    }

    private static void Wait(Controller controller, float seconds)
    {
        for (float t = 0f; t < seconds; t += 0.2f) controller.Step(0.2f);
    }

    private static void Following()
    {
        Mover first = Jet(1, new Point(300, 500), new Point(300, 900), 10f), second = Jet(2, new Point(300, 470), new Point(300, 900), 10f);
        Field(first, second);
        That(first.SpeedLimit == Controller.TaxiSpeed && second.SpeedLimit < 6f, "who follows keeps its distance, who leads does not brake for it");
        Mover beside = Jet(3, new Point(330, 500), new Point(330, 900));
        Field(first, beside);
        That(!beside.IsHeld, "a parallel taxiway is free");
    }

    private static void Meeting()
    {
        Mover near = Jet(1, new Point(300, 460), new Point(300, 900)), far = Jet(2, new Point(380, 500), new Point(100, 500));
        Field(near, far);
        That(!near.IsHeld && far.SpeedLimit < Controller.TaxiSpeed, "where two ways cross, the nearer one goes first");
        near.Phase = Phase.Outbound;
        far.Phase = Phase.Inbound;
        Field(near, far);
        That(!far.IsHeld && far.SpeedLimit > near.SpeedLimit, "a landed one goes before one on its way out");
    }

    private static void Runway()
    {
        Mover first = Jet(1, new Point(34, 0), new Point(0, 0)), second = Jet(2, new Point(-34, 0), new Point(0, 0));
        Controller field = Field(first, second);
        That(first.IsHeld != second.IsHeld, "of two at the runway, one may enter");
        Mover goes = first.IsHeld ? second : first, waits = first.IsHeld ? first : second;
        goes.Position = Main.Start;
        goes.Heading = goes.TakeoffDirection;
        goes.Phase = Phase.TakingOff;
        goes.Route.Clear();
        field.Step(0.2f);
        That(goes.MayRoll && waits.IsHeld && waits.IsWaitingForRunway, "it takes off while the other waits");
        goes.Position = new Point(0, 300);
        goes.Speed = 40f;
        field.Step(0.2f);
        That(!waits.IsHeld, "the other enters once the first is well down the runway");
    }

    private static Mover Lander(float distance) => new(9)
    {
        Position = new Point(0, -distance), Speed = 70f, HalfLength = 8f, HalfWidth = 5.5f, Airborne = true, Phase = Phase.Landing, Runway = Main,
    };

    private static void Landing()
    {
        Mover jet = Jet(1, new Point(34, 0), new Point(0, 0)), lander = Lander(1500f);
        Controller field = Field(jet, lander);
        That(jet.IsHeld, "nobody enters in front of a lander");
        Wait(field, 70f);
        That(!jet.IsHeld, "but after a long wait one that is still far out has to go round");
        jet.Position = new Point(0, 100);
        lander.Position = new Point(0, -300);
        field.Step(0.2f);
        That(lander.ShouldGoAround, "with somebody on the runway a lander goes round");
        lander = Lander(300f);
        Field(lander);
        That(!lander.ShouldGoAround, "and lands when it is clear");
    }

    private static void Parked()
    {
        Mover jet = Jet(1, new Point(300, 478), new Point(300, 900)), player = Jet(2, new Point(300, 500), new Point(300, 900));
        player.Phase = Phase.Other;
        Controller field = Field(jet, player);
        Wait(field, 100f);
        That(jet.IsHeld && !jet.ShouldLeave, "behind a parked aircraft it waits");
        Wait(field, 30f);
        That(jet.ShouldLeave, "for two minutes");
    }

    private static void Vehicles()
    {
        static Mover Taxiing(float speed = 10f) => Jet(1, new Point(300, 500), new Point(300, 900), speed);
        Point east = new(1, 0), north = new(0, 1);
        Mover With(Mover jet, Vehicle vehicle, float seconds = 0f)
        {
            var field = new Controller(new List<Strip> { Main });
            field.Movers.Add(jet);
            field.Vehicles.Add(vehicle);
            Wait(field, 0.2f + seconds);
            return jet;
        }
        That(With(Taxiing(), new Vehicle(new Point(300, 516), east, 0f, 8f, 3f)).IsHeld, "a truck on the taxiway is waited for");
        That(With(Taxiing(), new Vehicle(new Point(275, 520), east, 10f, 8f, 3f)).SpeedLimit < 5f, "and one that is about to cross it");
        That(With(Taxiing(), new Vehicle(new Point(308, 520), north, 0f, 8f, 3f)).SpeedLimit == Controller.TaxiSpeed, "but not one parked beside it");
        That(With(Taxiing(), new Vehicle(new Point(300, 480), north, 0f, 8f, 3f)).SpeedLimit == Controller.TaxiSpeed, "or one behind");
        That(With(Taxiing(0f), new Vehicle(new Point(300, 516), east, 0f, 8f, 3f), 15f).IsHeld, "after 15 seconds it is still waited for");
        That(!With(Taxiing(0f), new Vehicle(new Point(300, 516), east, 0f, 8f, 3f), 25f).IsHeld, "and one that doesn't go away holds nobody up for more than 20 seconds");
        Mover crossing = Jet(1, new Point(34, 0), new Point(0, 0));
        That(!With(crossing, new Vehicle(new Point(300, 520), east, 0f, 8f, 3f)).IsHeld, "a truck elsewhere changes nothing");
    }

    private static void Launches()
    {
        var line = new List<Mover>();
        for (int i = 0; i < 3; i++) line.Add(new Mover(i) { Phase = Phase.Outbound, StoodFor = 10f });
        That(Room.HasRoom(line.GetRange(0, 2), 1) && !Room.HasRoom(line, 1), "launches wait while three stand in line");
        That(Room.HasRoom(line, 2), "with a second runway there may be one more");
        foreach (Mover mover in line) mover.StoodFor = 0f;
        That(Room.HasRoom(line, 1), "three that roll are no line");
    }
}
