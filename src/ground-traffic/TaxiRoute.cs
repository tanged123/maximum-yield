using System.Collections.Generic;
using HarmonyLib;
using RoadPathfinding;
using UnityEngine;

namespace GroundTraffic;

/// <summary>Reads the way a taxiing aircraft is about to take from the game's pathfinder, and renews it when the taxiways change.</summary>
internal static class TaxiRoute
{
    /// <summary>As far as the controller looks, and some.</summary>
    private const float Far = 320f;

    private static readonly AccessTools.FieldRef<PathfindingAgent, List<GlobalPosition>> Waypoints = AccessTools.FieldRefAccess<PathfindingAgent, List<GlobalPosition>>("waypoints");
    private static readonly AccessTools.FieldRef<PathfindingAgent, List<Node>> Nodes = AccessTools.FieldRefAccess<PathfindingAgent, List<Node>>("nodes");
    private static readonly AccessTools.FieldRef<PathfindingAgent, Transform> MovingTarget = AccessTools.FieldRefAccess<PathfindingAgent, Transform>("movingTarget");
    private static readonly AccessTools.FieldRef<PathfindingAgent, GlobalPosition> Target = AccessTools.FieldRefAccess<PathfindingAgent, GlobalPosition>("targetPos");
    private static readonly AccessTools.FieldRef<PathfindingAgent, RoadPoint> EndingPoint = AccessTools.FieldRefAccess<PathfindingAgent, RoadPoint>("endingRoadPoint");

    /// <summary>The game only looks for a way to a place more than 10 m from the last one.</summary>
    private const float Elsewhere = 1000f;

    private static readonly List<Node> nodesLeft = new List<Node>();

    /// <summary>
    /// Finds the way anew if the airfield's taxiways were rebuilt since. That replaces every junction, as when a mod joins a
    /// new hangar to them during a match. The game's pathfinder still holds the old ones then and fails at every step, so the
    /// aircraft rolls on without steering.
    /// </summary>
    /// <returns>Whether there was anything to renew.</returns>
    internal static bool Renew(PathfindingAgent pathfinder, RoadNetwork network)
    {
        if (pathfinder == null || network == null || !network.Exists() || MovingTarget(pathfinder) != null) return false;
        List<Node> nodes = Nodes(pathfinder);
        if (nodes.Count == 0 || IsPartOf(nodes[0], network)) return false;
        GlobalPosition goal = Target(pathfinder);
        Target(pathfinder) = new GlobalPosition(goal.x + Elsewhere, goal.y, goal.z);
        pathfinder.Pathfind(network, goal, null);
        return true;
    }

    /// <summary>A junction's id is its place in the network's list.</summary>
    private static bool IsPartOf(Node node, RoadNetwork network) => node.id < network.nodes.Count && network.nodes[node.id] == node;

    internal static void Read(PathfindingAgent pathfinder, Mover mover)
    {
        mover.Route.Clear();
        if (pathfinder == null) return;
        Transform moving = MovingTarget(pathfinder);
        if (moving != null)
        {
            mover.Route.Add(Tower.ToPoint(moving.GlobalPosition()));
            return;
        }
        float length = Add(mover, Waypoints(pathfinder), 0f);
        // The game turns nodes into waypoints one road at a time, when it gets there. This does the same ahead of time.
        nodesLeft.Clear();
        nodesLeft.AddRange(Nodes(pathfinder));
        if (nodesLeft.Count == 0) return;
        for (; nodesLeft.Count > 2 && length < Far; nodesLeft.RemoveAt(0))
            length = Add(mover, RoadPathfinder.GetWaypointsBetweenNodes(nodesLeft[0], nodesLeft[1], out _), length);
        if (length >= Far) return;
        RoadPoint end = EndingPoint(pathfinder);
        // One node that isn't on the last road: the game can't go on from there either.
        if (nodesLeft.Count == 1 && end.road.startNode != nodesLeft[0] && end.road.endNode != nodesLeft[0]) return;
        Add(mover, RoadPathfinder.GetWaypointsFromEndNode(end, nodesLeft), length);
        mover.Route.Add(Tower.ToPoint(Target(pathfinder)));
    }

    private static float Add(Mover mover, List<GlobalPosition> points, float length)
    {
        foreach (GlobalPosition position in points)
        {
            Point point = Tower.ToPoint(position);
            Point from = mover.Route.Count > 0 ? mover.Route[mover.Route.Count - 1] : mover.Position;
            length += (point - from).Length;
            mover.Route.Add(point);
        }
        return length;
    }
}
