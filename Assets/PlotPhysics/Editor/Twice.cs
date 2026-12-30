using System;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace NexRush.PlotPhysics
{
    /// <summary>
    /// The tool can end up in a project twice: once from the .unitypackage in Assets, once from VCC or ALCOM in Packages. The two copies have different assembly names, so that
    /// everything still compiles and the VRChat SDK stays usable. But both have the same file ids, and Unity gives one of them new ones: what this copy saves would be lost
    /// later. So it does nothing except say how to put it right. An avatar that was set up before keeps working with the other copy.
    /// </summary>
    [InitializeOnLoad]
    internal static class Twice
    {
        static bool? found;
        public static bool Found { get { if (found == null) found = AppDomain.CurrentDomain.GetAssemblies().Any(a => a != typeof(PlotPhysics).Assembly && a.GetType(typeof(PlotPhysics).FullName) != null); return found.Value; } }
        static Twice() { if (Found) { var p = new Problem("installed_twice"); Debug.LogError("[" + ToolInfo.Name + "] " + p.Message + " " + p.Fix(false)); } }
    }
}
