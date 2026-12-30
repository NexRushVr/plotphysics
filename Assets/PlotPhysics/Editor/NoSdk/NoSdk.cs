using UnityEditor;
using UnityEngine;

namespace NexRush.PlotPhysics
{
    /// <summary>
    /// Exists only in a project without the VRChat SDK. Everything else is left out there, because it could not compile and would fill the Console with errors. As soon as the SDK is
    /// added, Unity leaves this out and compiles the rest.
    /// </summary>
    [InitializeOnLoad]
    internal static class NoSdk
    {
        static NoSdk() { Debug.LogError("[PlotPhysics] The VRChat SDK for avatars is not in this project, so PlotPhysics is off. Open the project in VCC or ALCOM and add \"VRChat SDK - Avatars\". PlotPhysics then appears under Tools.\nVRChat のアバター用 SDK がこのプロジェクトにないため、PlotPhysics は使えません。VCC か ALCOM でプロジェクトを開き、「VRChat SDK - Avatars」を追加してください。"); }
    }
}
