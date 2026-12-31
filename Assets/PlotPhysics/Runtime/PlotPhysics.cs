using System;
using System.Collections.Generic;
using UnityEngine;

namespace NexRush.PlotPhysics
{
    public static class ToolInfo
    {
        /// <summary>The visible name. Everything shown to the user is built from this one constant.</summary>
        public const string Name = "PlotPhysics";
        public const string Subtitle = "Realistic chest motion for adult avatars";
        /// <summary>The same without spaces, for hidden objects, the menu parameters and the temporary folder.</summary>
        public const string Id = "PlotPhysics";
        /// <summary>The full version, as in the name of the release. package.json leaves out the part about a test version.</summary>
        public const string Version = "0.3.0-beta.7";
        /// <summary>Size a new component starts with, in mL.</summary>
        public const float DefaultSize = 534.21f;
    }

    // Saved as a number on every avatar, softest to firmest: new ones only at the end
    public enum Support { None, Bikini, Bra, Sports, Max }

    /// <summary>
    /// One more bone that is moved. It gets gain * (movement of the breast), measured from its own resting place, in body axes where x points away
    /// from the middle, so the same numbers fit left and right. A bone below the left or right bone needs no entry to simply move along.
    /// An entry for the left or right bone itself changes how much that bone gets.
    /// </summary>
    [Serializable]
    public class OutputBone
    {
        public Transform bone;
        [Tooltip("How much of the movement this bone gets. 1 = all of it.")]
        public float follow = 1;
        [Tooltip("Optional 3x3 gain, one row per output axis (outward, up, forward). Multiplied by Follow.")]
        public Vector3 outward = Vector3.right, up = Vector3.up, forward = Vector3.forward;
    }

    /// <summary>A garment and the support it gives while it is switched on.</summary>
    [Serializable]
    public class Garment { public GameObject item; public Support support = Support.Bra; }

    /// <summary>
    /// Settings only. The rig is made on the copy of the avatar that VRChat builds, and this component is removed there.
    /// </summary>
    [AddComponentMenu("NexRush/" + ToolInfo.Name)]
    [DisallowMultipleComponent]
    [HelpURL("https://github.com/NexRushVr/plotphysics#readme")]
    public class PlotPhysics : MonoBehaviour, VRC.SDKBase.IEditorOnly
    {
        // Empty = found automatically at build time.
        public Transform leftBone, rightBone;
        [Tooltip("Only needed when a breast has several bones that must move differently.")]
        public List<OutputBone> extraBones = new List<OutputBone>();

        [Tooltip("Volume of one breast in millilitres on a body 1.70 m tall. The rig is then scaled to this avatar.")]
        public float sizeMl = ToolInfo.DefaultSize;
        public Support support = Support.Bra;
        [Tooltip("1 = true to life.")]
        public float strength = 1;

        // Fine tuning, usually filled in by "Paste recipe".
        public float softness = 1;
        public float damping = 1;
        public float sideScale = 1;
        public float forwardScale = 1;

        [Tooltip("Build without hand reactions, Dials or automatic outfit support. Uses What is worn from setup.")]
        public bool light;
        public bool slider = true;
        [Tooltip("A second in-game dial for softness.")]
        public bool softnessDial;
        [Tooltip("While one of these is switched on, its support counts instead of the normal one. If several are on, the firmest one wins.")]
        public List<Garment> clothes = new List<Garment>();
        public bool touch = true;
        [Tooltip("Adds the small pull of swinging arms. An arm that is held still adds nothing. Costs 3 to 5 more constraints.")]
        public bool armSwing = true;                                            // was "armLevers" before the first release; scenes from then take the new default

        [Tooltip("Height of the body in metres. 0 = worked out from the avatar's view position.")]
        public float bodyHeight;
        [HideInInspector] public bool chestDepth;

        public bool adultConfirmed;
        [Tooltip("Yes, this avatar may lose all its PhysBones, contacts and constraints on Android and iOS, because this tool takes it above a limit there.")]
        public bool mobileLossAccepted;
    }
}
