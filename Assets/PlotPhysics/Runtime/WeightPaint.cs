using System;
using System.Collections.Generic;
using UnityEngine;

namespace NexRush.PlotPhysics
{
    /// <summary>Brush strokes: how much more or less each painted vertex follows the breast. Belongs to one exact mesh, recognised by its fingerprint.
    /// In a file of its own name, otherwise Unity saves it without a link to this class and the strokes are lost after a restart.</summary>
    public class WeightPaint : ScriptableObject
    {
        [Serializable] public class Layer { public string mesh, fingerprint; public int vertices; public List<int> index = new List<int>(); public List<float> change = new List<float>(); }
        public List<Layer> layers = new List<Layer>();
        public bool Any { get { foreach (var l in layers) if (l.index.Count > 0) return true; return false; } }
    }
}
