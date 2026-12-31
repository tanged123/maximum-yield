namespace PackCheck;

/// <summary>What one DLL says about itself.</summary>
internal sealed class Facts
{
    public string File { get; set; } = "";
    public string Assembly { get; set; } = "";
    public List<PluginFact> Plugins { get; } = new();
    public List<PatchFact> Patches { get; } = new();

    /// <summary>Methods of the game or of other mods that it looks up by name.</summary>
    public SortedSet<string> Lookups { get; } = new();

    /// <summary>Those that it may patch somewhere else in its code: all but the ones it only asks Harmony about.</summary>
    public SortedSet<string> MayPatch { get; } = new();

    /// <summary>Types and members it uses that the DLL they should be in doesn't have. DLLs that weren't given aren't judged.</summary>
    public SortedSet<string> Missing { get; } = new();

    /// <summary>Methods it patches or looks up by name that their class in the game doesn't have.</summary>
    public SortedSet<string> Gone { get; } = new();

    /// <summary>
    /// Methods called Prepare or Cleanup in a class of patches that the mod also calls itself. Harmony runs methods of these names on
    /// its own, so they run twice.
    /// </summary>
    public SortedSet<string> RunTwice { get; } = new();

    /// <summary>Unity's own window drawing: the types with an OnGUI method.</summary>
    public SortedSet<string> Windows { get; } = new();

    /// <summary>"Type.Method: search" for each search through the whole scene that runs every frame.</summary>
    public SortedSet<string> FrameSearches { get; } = new();

    /// <summary>All text constants that a rule looks for.</summary>
    public SortedSet<string> Strings { get; } = new();

    /// <summary>The names of the DLLs it refers to.</summary>
    public SortedSet<string> References { get; } = new();

    /// <summary>"Type.Member" of the methods it calls that a rule looks for.</summary>
    public SortedSet<string> Calls { get; } = new();
}

internal sealed record PluginFact(string Guid, string Name, string Version, List<string> Needs);

/// <summary>Kind: prefix, skip (a prefix that can leave out the original), postfix, transpiler or finalizer.</summary>
internal sealed record PatchFact(string Target, string Kind, string By);
