using Unity.Collections;
using UnityEngine.Jobs;
using UniGLTF.SpringBoneJobs.Blittables;
#if ENABLE_SPRINGBONE_BURST
using Unity.Burst;
#endif

namespace UniGLTF.SpringBoneJobs
{

#if ENABLE_SPRINGBONE_BURST
    [BurstCompile]
#endif
    public struct PullTransformJob : IJobParallelForTransform
    {
        [WriteOnly] public NativeArray<BlittableTransform> Transforms;

        public void Execute(int index, TransformAccess transform)
        {
            Transforms[index] = new BlittableTransform
            {
                position = transform.position,
                rotation = transform.rotation,
                localPosition = transform.localPosition,
                localRotation = transform.localRotation,
                localScale = transform.localScale,
                // worldToLocalMatrix is intentionally not pulled: it costs an extra
                // native getter (and a matrix inversion) per transform, while
                // UpdateFastSpringBoneJob only needs it for spring centers, which
                // it can derive from the localToWorldMatrix once per spring.
                localToWorldMatrix = transform.localToWorldMatrix,
            };
        }
    }
}
