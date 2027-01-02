using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;

namespace MaximumYield.Shared;

/// <summary>Finds the methods that read one field, so that they can be told something else. Reading the code properly would take seconds for a whole mod.</summary>
internal sealed class FieldReads
{
    private readonly FieldInfo wanted;
    private readonly Dictionary<(Module, int), bool> known = new Dictionary<(Module, int), bool>();

    internal FieldReads(FieldInfo wanted) => this.wanted = wanted;

    /// <summary>All methods and constructors of a mod that read it.</summary>
    internal IEnumerable<MethodBase> In(Assembly mod) =>
        AccessTools.GetTypesFromAssembly(mod).Where(type => !type.ContainsGenericParameters)
            .SelectMany(type => AccessTools.GetDeclaredMethods(type).Cast<MethodBase>().Concat(AccessTools.GetDeclaredConstructors(type, false)))
            .Where(method => !method.ContainsGenericParameters && Has(method));

    /// <summary>Looks for the instruction that loads the field.</summary>
    internal bool Has(MethodBase method)
    {
        byte[] code;
        try
        {
            code = method.GetMethodBody()?.GetILAsByteArray();
        }
        catch (TypeLoadException)
        {
            return false; // it uses something that this game doesn't have, so it can't run either
        }
        if (code == null) return false;
        for (int i = 0; i + 4 < code.Length; i++)
            if (code[i] == OpCodes.Ldfld.Value && IsWanted(method.Module, BitConverter.ToInt32(code, i + 1))) return true;
        return false;
    }

    private bool IsWanted(Module module, int token)
    {
        // A field of this assembly or a reference to another's. Anything else is a part of some other instruction.
        int table = token >> 24;
        if (table != 0x04 && table != 0x0A) return false;
        if (known.TryGetValue((module, token), out bool right)) return right;
        try
        {
            right = module.ResolveMember(token) is FieldInfo field && field.Name == wanted.Name && field.DeclaringType == wanted.DeclaringType;
        }
        catch (Exception)
        {
            right = false; // not a token after all
        }
        known[(module, token)] = right;
        return right;
    }
}
