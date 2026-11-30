using UnityEngine;

namespace Fargolar.EditorTools
{
    /// <summary>
    /// The working copy of a layer in the painting tool. It is a ScriptableObject so that Unity's Undo system
    /// (Ctrl+Z / Ctrl+Y) can be used: the state of this object is recorded before every brush stroke.
    /// Never written to disk; saving turns it into a PNG.
    /// </summary>
    public class ResourceLayerData : ScriptableObject
    {
        public ResourceType type;
        public int width;
        public int height;
        public byte[] values;
        public bool dirty;
    }
}
