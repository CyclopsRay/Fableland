using System;
using System.Collections.Generic;

namespace Fableland.Map;

/// <summary>
/// The city-field VOID clock (MapGDD §8). Early pulses consume the geometrically furthest half
/// of a realm's LV1/LV2 cities; later pulses consume full level bands. A city owns its complete
/// control field, so rendering and run-state devour share this one deterministic schedule.
/// </summary>
public static class VoidSchedule
{
    public const int FirstLevelHalfDay = 10;
    public const int FirstLevelAllDay = 20;
    public const int SecondLevelHalfDay = 30;
    public const int SecondLevelAllDay = 40;
    public const int ThirdLevelAllDay = 43;
    public const int AllOuterCitiesDay = 45;

    /// <summary>Ground the VOID takes at the end of this day: a city on the schedule, or a function node
    /// most of whose cities are gone by tonight (<see cref="FunctionFalls"/>). What the map makes flicker,
    /// and what Finish the Day warns about when the player stands on it.</summary>
    public static bool IsFlickering(MapGraph graph, MapNode node, int day)
    {
        if (node == null || node.Devoured) return false;
        if (ShouldDevour(graph, node, day)) return true;
        return IsFunction(node) && FunctionFalls(graph, node, day);
    }

    /// <summary>A function node of the outer realms: it stands on a road (a hub, an event) or off the coast
    /// (the ship a run starts on), holds no field of its own, and lasts only as long as the cities it joins.</summary>
    public static bool IsFunction(MapNode node) =>
        node != null && node.WorldIndex >= 0
        && (node.Kind == NodeKind.TransportHub || node.Kind == NodeKind.Event || node.IsShip);

    /// <summary>Whether a function node goes: a strict majority of the cities it is joined to is gone
    /// (MapGDD §8) — devoured already, or, with a <paramref name="day"/>, taken at that day's end. A node
    /// joined to no city stays: the ship at sea. Asked for every pin of the map every frame, so it
    /// makes no list of its own (the half-day rule's sort, on days 10 and 30, is <see cref="ShouldDevour"/>'s).</summary>
    public static bool FunctionFalls(MapGraph graph, MapNode node, int day = 0)
    {
        int cities = 0, lost = 0;
        foreach (MapEdge edge in graph.EdgesOf(node))
        {
            MapNode other = edge.Other(node);
            if (!other.IsCombat) continue;
            cities++;
            if (other.Devoured || (day > 0 && ShouldDevour(graph, other, day))) lost++;
        }
        return cities > 0 && lost * 2 > cities;
    }

    public static bool ShouldDevour(MapGraph graph, MapNode node, int day)
    {
        if (graph == null || node == null || !node.IsCombat || node.WorldIndex < 0) return false;
        return day switch
        {
            FirstLevelHalfDay => node.Level == 1 && IsFurthestHalf(graph, node),
            FirstLevelAllDay => node.Level == 1,
            SecondLevelHalfDay => node.Level == 2 && IsFurthestHalf(graph, node),
            SecondLevelAllDay => node.Level == 2,
            ThirdLevelAllDay => node.Level == 3,
            AllOuterCitiesDay => true,
            _ => false,
        };
    }

    private static bool IsFurthestHalf(MapGraph graph, MapNode node)
    {
        var peers = new List<MapNode>();
        foreach (MapNode candidate in graph.Nodes)
            if (candidate.WorldIndex == node.WorldIndex && candidate.IsCombat && candidate.Level == node.Level)
                peers.Add(candidate);
        peers.Sort((a, b) =>
        {
            int byDistance = b.Pos.DistanceSquaredTo(graph.Center).CompareTo(a.Pos.DistanceSquaredTo(graph.Center));
            return byDistance != 0 ? byDistance : string.CompareOrdinal(a.Id, b.Id);
        });
        int limit = (peers.Count + 1) / 2;
        for (int i = 0; i < limit; i++)
            if (peers[i] == node) return true;
        return false;
    }
}
