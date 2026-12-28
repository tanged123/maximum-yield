using System;
using System.Linq;
using UnityEngine;
using Object = UnityEngine.Object;

namespace TankPack;

/// <summary>The command posts: one of the game's radar trucks with our shelter, whose radar goes up on a mast when the truck stops.</summary>
internal sealed partial class Build
{
    /// <param name="at">Where our shelter stands on the truck.</param>
    internal void CommandPost(Vector3 at)
    {
        // The mast has three tubes. Each slides this far out of the one below it, all at the same time.
        const float stroke = 1.42f, rate = .2f;
        Transform shelter = Find("upfit"), hinge = Find("upfit/radarHinge"), head = Find("upfit/radarHinge/radar");
        var radar = root.GetComponentInChildren<Radar>(true);
        object raised = Of.Vehicle.Folding[unit].Cast<object>().Single(f => (Radar)FoldingRadar.GetValue(f) == radar);

        // The truck's legs hang on the shelter, so that part stays where it is and our shape moves instead.
        Vector3 offset = at - shelter.localPosition;
        file.Change("chassis", s => s.Moved(offset));
        Wear(shelter, "chassis");
        Solid(shelter, "chassis");
        Transform dish = Child(shelter, "dish");
        dish.localPosition = offset + file.Pivots["turret"];
        Wear(dish, "turret");

        Transform below = shelter;
        Vector3 up = offset + file.Pivots["mast1"], down = new Vector3(0f, stroke, 0f);
        foreach (string tube in new[] { "mast1", "mast2", "mast3" })
        {
            Transform mast = Child(below, tube);
            mast.localPosition = up - down;
            Wear(mast, tube);
            if (below == shelter)
            {
                // The game's own entry switches the radar on once it is up.
                SetFolding(raised, "transform", mast);
                SetFolding(raised, "deployRate", rate);
                foreach (string angle in new[] { "angleStowed", "angleDeployed" }) SetFolding(raised, angle, Vector3.zero);
                SetFolding(raised, "positionStowed", up - down);
                SetFolding(raised, "positionDeployed", up);
                SetFolding(raised, "disableWhenStowed", false);
            }
            else Fold(Of.Vehicle.Folding[unit].Cast<object>().Append(NewFolding(mast, rate, up - down, up)));
            below = mast;
            up = Vector3.zero;
        }

        head.SetParent(below, false);
        Put(head, "radar", "mast3");
        Wear(head, "radar");
        Object.DestroyImmediate(hinge.gameObject);
        if (head.TryGetComponent(out BoxCollider box))
        {
            Bounds panel = file.Near["radar"].Bounds();
            box.center = panel.center;
            box.size = panel.size;
        }
        Of.Detector.Scanner[radar] = head;
        Of.Detector.Shared[radar] = true;
        foreach (object spin in Of.Detector.Spins[radar]) Of.Detector.SpinPart.SetValue(spin, head);
    }
}
