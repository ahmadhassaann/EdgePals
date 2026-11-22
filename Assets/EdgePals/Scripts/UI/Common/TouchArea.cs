using UnityEngine;
using UnityEngine.UI;

namespace EdgePals.UI
{
    /// <summary>
    /// An invisible raycast target: makes a button's touch area bigger than its art (the
    /// 120 px rule) without drawing anything or adding to the canvas mesh.
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class TouchArea : Graphic
    {
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
        }
    }
}
