using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace NexRush.PlotPhysics
{
    /// <summary>What happens to the weights of one garment on the chest or on the Butt. Saved as a number: new ones only at the end.</summary>
    public enum ClothWay { Leave, Follow, Stiff }

    [Serializable]
    public class ClothChoice { public SkinnedMeshRenderer mesh; public ClothWay way; }

    /// <summary>
    /// Optional companion of the main component, on the same object: how each garment on the chest moves. Settings only. The new weights are made on the
    /// copy of the avatar that is uploaded; the garment's own files are never changed. A garment that is not in the list is left as it is.
    /// </summary>
    [AddComponentMenu("NexRush/" + ToolInfo.Name + " Fix outfit weight painting")]      // what people read; the class and its fields keep their names
    [DisallowMultipleComponent]
    public class ClothesWeights : MonoBehaviour, VRC.SDKBase.IEditorOnly
    {
        public List<ClothChoice> garments = new List<ClothChoice>();
        /// <summary>The choices for the Butt. Used only on an avatar whose Butt moves.</summary>
        public List<ClothChoice> butt = new List<ClothChoice>();
        /// <summary>Which mesh is the body, asked only where two could be. Empty: the tool finds it.</summary>
        public SkinnedMeshRenderer body;
        List<ClothChoice> List(bool onButt) { return onButt ? butt : garments; }
        public ClothWay Of(SkinnedMeshRenderer r, bool onButt = false) { var c = List(onButt).LastOrDefault(x => x != null && x.mesh == r); return c == null ? ClothWay.Leave : c.way; }
        /// <summary>The garments that are not left as they are, each once.</summary>
        public IEnumerable<SkinnedMeshRenderer> Chosen { get { return ChosenOn(false); } }
        public IEnumerable<SkinnedMeshRenderer> ChosenOn(bool onButt) { return List(onButt).Where(c => c != null && c.mesh).Select(c => c.mesh).Distinct().Where(m => Of(m, onButt) != ClothWay.Leave); }
        public void Set(SkinnedMeshRenderer r, ClothWay way, bool onButt = false) { var l = List(onButt); l.RemoveAll(c => c == null || !c.mesh || c.mesh == r); if (way != ClothWay.Leave) l.Add(new ClothChoice { mesh = r, way = way }); }
    }
}
