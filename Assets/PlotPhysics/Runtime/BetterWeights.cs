using System;
using System.Collections.Generic;
using UnityEngine;

namespace NexRush.PlotPhysics
{
    /// <summary>
    /// Optional companion of the main component, on the same object: smoother skin weights for the breast, made on the copy of the avatar that is
    /// uploaded. The avatar's own meshes are never changed. Off until the amount is above zero or something is painted.
    /// </summary>
    [AddComponentMenu("NexRush/" + ToolInfo.Name + " Smooth body weight painting")]
    [DisallowMultipleComponent]
    public class BetterWeights : MonoBehaviour, VRC.SDKBase.IEditorOnly
    {
        [Range(0, 1), Tooltip("0 = the avatar's own weights, 1 = the new ones.")]
        public float amount;
        [Tooltip("Carry the same change over to clothes that lie on the breast.")]
        public bool clothes = true;
        [Tooltip("Clothes that should stay as they are, for example armour.")]
        public List<SkinnedMeshRenderer> leave = new List<SkinnedMeshRenderer>();
        [Tooltip("For avatars without breast bones: add one per side on the uploaded copy.")]
        public bool addBones;
        [Tooltip("Your own brush strokes. Holds numbers per vertex only, no part of the model.")]
        public WeightPaint paint;
        public bool Active { get { return amount > 0 || addBones || paint && paint.Any; } }
    }
}
