using System;
using System.Collections.Generic;
using UnityEngine;

// Turns a whole World into plain data, and fills a new one with it. What is inside a building does SavedState.
public static class WorldSave
{
    private const int PriceLevel = 10;   // how many times more everything costs than in the first version

    // ---- Saving ----

    public static Dictionary<string, object> Read(World world, BuildRegistry registry)
    {
        SavedState state = new(new SaveKeys(registry), world);
        world.RefreshNetworks();

        List<object> builds = new(), pipes = new(), wires = new();
        foreach (Build build in world.Builds.Values) builds.Add(Read(build, state));
        foreach (Pipe pipe in world.Pipes.Values)
            pipes.Add(new Dictionary<string, object>
            {
                { "Id", pipe.InstanceID }, { "Kind", pipe.Definition.Key }, { "X", pipe.Position.x }, { "Y", pipe.Position.y },
                { "Joined", (int)pipe.Connections }
            });
        foreach (Wire wire in world.Wires.Values)
            wires.Add(new Dictionary<string, object>
            {
                { "Id", wire.InstanceID }, { "From", wire.From.InstanceID }, { "FromPoint", wire.Start.Point },
                { "To", wire.To.InstanceID }, { "ToPoint", wire.End.Point }
            });

        return new Dictionary<string, object>
        {
            { "NextId", world.NextInstanceID }, { "Builds", builds }, { "Pipes", pipes }, { "Networks", ReadNetworks(world) },
            { "Wires", wires }, { "Weather", state.Read(world.Weather) }, { "Wallet", state.Read(world.Wallet) },
            { "PriceLevel", PriceLevel }, { "Air", state.Read(world.Air) }, { "DataWires", ReadDataWires(world) }
        };
    }

    private static List<object> ReadDataWires(World world)
    {
        List<object> wires = new();
        foreach (DataWire wire in world.Data.All.Values)
        {
            Dictionary<string, object> saved = new()
            {
                { "Id", wire.InstanceID }, { "From", wire.From.Build.InstanceID }, { "FromSignal", wire.From.Key },
                { "To", wire.To.Build.InstanceID }, { "ToSignal", wire.To.Key }
            };
            if (wire.Target.LogicState is (float before, float last))
            {
                saved.Add("Before", before);
                saved.Add("Last", last);
            }
            wires.Add(saved);
        }
        return wires;
    }

    private static Dictionary<string, object> Read(Build build, SavedState state)
    {
        build.Task?.PrepareSaving();
        Dictionary<string, object> data = new()
        {
            { "Id", build.InstanceID }, { "Kind", build.Definition.Key }, { "X", build.Position.x }, { "Y", build.Position.y },
            { "Turn", build.Rotation }, { "State", state.Read(build) }
        };
        if (build.Fixture != null) data.Add("Setting", build.Fixture.Setting);

        Dictionary<string, object> setBy = new();   // who set its signals last
        if (build.HasBoard)
            foreach (Signal signal in build.Board.Signals)
                if (signal.LastSetBy != SetBy.Nobody) setBy.Add(signal.Key, (int)signal.LastSetBy);
        if (setBy.Count > 0) data.Add("SetBy", setBy);
        return data;
    }

    // What is in the pipes, and which pipes share it: their IDs, and for one inside a building also which one it is there
    private static List<object> ReadNetworks(World world)
    {
        Dictionary<PipeNetwork, List<object>> pipesOf = new();
        foreach (Pipe pipe in world.Pipes.Values) Add(pipe, 0);
        foreach (Build build in world.Builds.Values)
            for (int i = 0; build.InnerPipes != null && i < build.InnerPipes.Pipes.Count; i++) Add(build.InnerPipes.Pipes[i], i);

        List<object> networks = new();
        foreach ((PipeNetwork network, List<object> pipes) in pipesOf)
        {
            List<object> contents = new();
            foreach (NodeState content in network.Contents)
                if (content.Amount > 0)
                    contents.Add(new Dictionary<string, object>
                    {
                        { "Resource", content.Resource.Key }, { "Amount", content.Amount }, { "Temperature", content.Temperature }
                    });
            if (contents.Count > 0) networks.Add(new Dictionary<string, object> { { "Pipes", pipes }, { "Contents", contents } });
        }
        return networks;

        void Add(Pipe pipe, int index)
        {
            if (!pipesOf.TryGetValue(pipe.Network, out List<object> pipes)) pipesOf.Add(pipe.Network, pipes = new List<object>());
            pipes.Add(pipe.InstanceID);
            pipes.Add(index);
        }
    }

    // ---- Loading ----

    // The world has to be empty. Returns how many buildings and pipes aren't in the game anymore, or don't fit.
    public static int Write(Dictionary<string, object> data, World world, BuildRegistry registry)
    {
        SaveKeys keys = new(registry);
        SavedState state = new(keys, world);
        int lost = 0;

        List<(Build build, Dictionary<string, object> saved)> builds = new();
        foreach (Dictionary<string, object> saved in GetList(data, "Builds"))
        {
            if (keys.TryFind(GetText(saved, "Kind"), out BuildDefinition definition) &&
                TryAdd(world, definition, saved, out Build build)) builds.Add((build, saved));
            else lost++;
        }
        foreach (Dictionary<string, object> saved in GetList(data, "Pipes"))
        {
            bool isFound = keys.TryFind(GetText(saved, "Kind"), out PipeDefinition definition);
            if (!isFound || !world.Restore(new Pipe(GetWhole(saved, "Id"), definition, GetCell(saved))
                { Connections = (PipeSides)GetWhole(saved, "Joined") })) lost++;
        }
        foreach (Dictionary<string, object> saved in GetList(data, "Networks")) WriteNetwork(saved, world, keys);
        foreach (Dictionary<string, object> saved in GetList(data, "Wires"))
            if (TryGetEnd(saved, "From", world, out WireEnd from) && TryGetEnd(saved, "To", world, out WireEnd to))
                world.Restore(new Wire(GetWhole(saved, "Id"), from, to));

        // Now that they are all there, because one can point at another
        foreach ((Build build, Dictionary<string, object> saved) in builds) Fill(build, saved, state);
        if (data.TryGetValue("DataWires", out object dataWires)) WriteDataWires((List<object>)dataWires, world);
        state.Write(world.Weather, (Dictionary<string, object>)data["Weather"]);
        state.Write(world.Wallet, (Dictionary<string, object>)data["Wallet"]);
        // Everything became ten times as expensive once, and money from before that is worth the same
        if (!data.ContainsKey("PriceLevel")) world.Wallet.Pay(-world.Wallet.Money * (PriceLevel - 1));
        if (data.TryGetValue("Air", out object air)) state.Write(world.Air, (Dictionary<string, object>)air);   // older saves don't have it
        world.NextInstanceID = GetWhole(data, "NextId");
        return lost;
    }

    private static void WriteDataWires(List<object> wires, World world)
    {
        foreach (Dictionary<string, object> saved in wires)
        {
            if (!world.Builds.TryGetValue(GetWhole(saved, "From"), out Build from) ||
                !world.Builds.TryGetValue(GetWhole(saved, "To"), out Build to)) continue;
            DataWire wire = new(GetWhole(saved, "Id"), new DataEnd(from, GetText(saved, "FromSignal")), new DataEnd(to, GetText(saved, "ToSignal")));
            if (world.Restore(wire) && saved.TryGetValue("Before", out object before))
                wire.Target.RestoreLogic(((float)before, (float)saved["Last"]));
        }
    }

    private static bool TryAdd(World world, BuildDefinition definition, Dictionary<string, object> saved, out Build build)
    {
        build = new Build(GetWhole(saved, "Id"), definition, GetCell(saved), GetWhole(saved, "Turn"));
        // First, because a closed valve has other pipes than an open one
        if (saved.ContainsKey("Setting")) world.SetFixture(build, GetWhole(saved, "Setting"));
        return world.Restore(build);
    }

    private static void Fill(Build build, Dictionary<string, object> saved, SavedState state)
    {
        state.Write(build, (Dictionary<string, object>)saved["State"]);
        build.Task?.FinishLoading();
        if (!saved.TryGetValue("SetBy", out object setBy)) return;
        foreach ((string key, object by) in (Dictionary<string, object>)setBy)
            if (build.Board.TryGetSignal(key, out Signal signal)) signal.Restore((SetBy)Convert.ToInt32(by));
    }

    // Works like after a change: the pipes know what they shared, and the next step makes the real networks from that
    private static void WriteNetwork(Dictionary<string, object> saved, World world, SaveKeys keys)
    {
        PipeNetwork network = null;
        List<object> pipes = GetList(saved, "Pipes");
        for (int i = 0; i + 1 < pipes.Count; i += 2)
        {
            if (!TryGetPipe(world, Convert.ToInt32(pipes[i]), Convert.ToInt32(pipes[i + 1]), out Pipe pipe)) continue;
            network ??= new PipeNetwork(pipe.Kind);
            network.Add(pipe);
            pipe.Network = network;
        }
        if (network == null) return;

        foreach (Dictionary<string, object> content in GetList(saved, "Contents"))
            if (keys.TryFind(GetText(content, "Resource"), out ResourceDefinition resource))
                network.Receive(resource, GetWhole(content, "Amount"), (float)content["Temperature"]);
    }

    private static bool TryGetPipe(World world, int id, int index, out Pipe pipe)
    {
        if (world.Pipes.TryGetValue(id, out pipe)) return true;
        if (!world.Builds.TryGetValue(id, out Build build) || build.InnerPipes == null || index >= build.InnerPipes.Pipes.Count) return false;
        pipe = build.InnerPipes.Pipes[index];
        return true;
    }

    private static bool TryGetEnd(Dictionary<string, object> saved, string side, World world, out WireEnd end)
    {
        end = default;
        int point = GetWhole(saved, side + "Point");
        if (!world.Builds.TryGetValue(GetWhole(saved, side), out Build build)) return false;
        if (point >= build.Definition.Power.Points.Length) return false;
        end = new WireEnd(build, point);
        return true;
    }

    private static List<object> GetList(Dictionary<string, object> data, string name) => (List<object>)data[name];
    private static string GetText(Dictionary<string, object> data, string name) => (string)data[name];
    private static int GetWhole(Dictionary<string, object> data, string name) => Convert.ToInt32(data[name]);
    private static Vector2Int GetCell(Dictionary<string, object> data) => new(GetWhole(data, "X"), GetWhole(data, "Y"));
}
