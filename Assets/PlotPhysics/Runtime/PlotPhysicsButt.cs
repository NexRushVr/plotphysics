using UnityEngine;
using UnityEngine.Serialization;
using UnityEngine.Scripting.APIUpdating;

namespace NexRush.PlotPhysics
{
    public enum ButtSize { Small, Medium, Large }
    public enum BellyShape { Flat, Normal, Round }
    public enum ButtSupport { NothingTight, Leggings, Jeans }

    /// <summary>Saved only when a creator enables Butt. The main component holds the shared adult confirmation.</summary>
    [AddComponentMenu("")]
    [DisallowMultipleComponent]
    [MovedFrom(true, "NexRush.PlotPhysics", null, "PlotPhysicsHips")]
    public sealed class PlotPhysicsButt : MonoBehaviour, VRC.SDKBase.IEditorOnly
    {
        public bool chest = true;
        [HideInInspector] public bool levelRig;
        [FormerlySerializedAs("hipRigRevision"), HideInInspector] public int buttRigRevision;
        public ButtSize size = ButtSize.Medium;
        [HideInInspector] public ButtSupport support;
        public bool thighs, belly;
        public BellyShape bellyShape = BellyShape.Normal;
        public float sizeMl; // zero uses the named fallback
        public float depthMm; // measured projection, zero for a typed size
        public bool sizeRough;
        public float softness = 1;
        public float bounce;
        public float strength = 1;
        public bool dial = true;
    }
}
