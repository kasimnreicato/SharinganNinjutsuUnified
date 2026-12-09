using UnityEngine;
using Verse;

namespace NinjutsuSystem
{
    public sealed class PawnRenderNodeWorker_TailedBeastRoot : PawnRenderNodeWorker
    {
        public override Vector3 OffsetFor(PawnRenderNode node, PawnDrawParms parms, out Vector3 pivot)
        { pivot = Vector3.zero; return Vector3.zero; }
        public override Quaternion RotationFor(PawnRenderNode node, PawnDrawParms parms) => Quaternion.identity;
        public override Vector3 ScaleFor(PawnRenderNode node, PawnDrawParms parms) => Vector3.one;
    }

    public sealed class PawnRenderNodeWorker_TailedBeastBody : PawnRenderNodeWorker_AnimalBody
    {
        public override Vector3 OffsetFor(PawnRenderNode node, PawnDrawParms parms, out Vector3 pivot)
        {
            pivot = Vector3.zero;
            // Match ordinary animals (including thrumbos): center the graphic on its map position.
            // Keep animation displacement disabled so the large sprite does not wobble.
            return node.PrimaryGraphic?.DrawOffset(parms.facing) ?? Vector3.zero;
        }

        public override Quaternion RotationFor(PawnRenderNode node, PawnDrawParms parms) => Quaternion.identity;

        public override Vector3 ScaleFor(PawnRenderNode node, PawnDrawParms parms)
        {
            // The base worker retains animal sizing and static graphic state, but skips animation scaling.
            parms.flags |= PawnRenderFlags.Portrait;
            return base.ScaleFor(node, parms);
        }
    }
}
