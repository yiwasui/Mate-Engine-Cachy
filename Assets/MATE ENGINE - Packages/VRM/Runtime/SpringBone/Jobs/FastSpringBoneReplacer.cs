using System.Collections.Generic;
using UnityEngine;
using UniGLTF.SpringBoneJobs.InputPorts;
using UniGLTF.SpringBoneJobs.Blittables;
using UniGLTF;
using System.Threading;
using System.Threading.Tasks;
using System.Linq;
using UniGLTF.Utils;


namespace VRM.SpringBoneJobs
{
    public static class FastSpringBoneReplacer
    {
        public static async Task<FastSpringBoneBuffer> MakeBufferAsync(
            GameObject root,
            IAwaitCaller awaitCaller = null,
            CancellationToken token = default,
            IReadOnlyDictionary<Transform, Quaternion> initialLocalRotations = null)
        {
            var components = root.GetComponentsInChildren<VRMSpringBone>();
            var localRotations = initialLocalRotations ?? CaptureLocalRotations(root);

            var springs = new List<FastSpringBoneSpring>();
            foreach (var component in components)
            {
                var colliders = new List<FastSpringBoneCollider>();
                if (component.ColliderGroups != null)
                {
                    foreach (var group in component.ColliderGroups)
                    {
                        if (group == null) continue;
                        if (awaitCaller != null)
                        {
                            await awaitCaller.NextFrame();
                            token.ThrowIfCancellationRequested();
                        }

                        foreach (var collider in group.Colliders)
                        {
                            if (collider == null) continue;

                            var c = new FastSpringBoneCollider
                            {
                                Transform = group.transform,
                                Collider = new BlittableCollider
                                {
                                    offset = collider.Offset,
                                    radius = collider.Radius,
                                    tailOrNormal = default,
                                    colliderType = BlittableColliderType.Sphere
                                }
                            };
                            colliders.Add(c);
                        }
                    }
                }
                var springColliders = colliders.ToArray();

                // One VRMSpringBone can own many root bones (hair strands, skirt
                // panels, ...). FastSpringBone simulates contiguous chains, so each
                // root bone has to become its own spring.
                foreach (var springRoot in component.RootBones)
                {
                    if (springRoot == null) continue;
                    if (awaitCaller != null)
                    {
                        await awaitCaller.NextFrame();
                        token.ThrowIfCancellationRequested();
                    }

                    var joints = new List<FastSpringBoneJoint>();
                    Traverse(joints, component, springRoot, localRotations);
                    if (joints.Count == 0) continue;

                    springs.Add(new FastSpringBoneSpring
                    {
                        center = component.m_center,
                        colliders = springColliders,
                        joints = joints.ToArray(),
                    });
                }
            }

            return new FastSpringBoneBuffer(root.transform, springs.ToArray());
        }

        /// <summary>
        /// Bind-pose local rotations for every transform under root. Uses the
        /// importer's initial transform states when available, otherwise the
        /// current rotations.
        /// </summary>
        public static Dictionary<Transform, Quaternion> CaptureLocalRotations(GameObject root)
        {
            var result = new Dictionary<Transform, Quaternion>();
            var runtime = root.GetComponent<RuntimeGltfInstance>();
            if (runtime != null && runtime.InitialTransformStates != null && runtime.InitialTransformStates.Count > 0)
            {
                foreach (var kv in runtime.InitialTransformStates)
                {
                    result[kv.Key] = kv.Value.LocalRotation;
                }
                return result;
            }
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t != null) result[t] = t.localRotation;
            }
            return result;
        }

        static void Traverse(List<FastSpringBoneJoint> joints, VRMSpringBone spring, Transform joint, IReadOnlyDictionary<Transform, Quaternion> localRotations)
        {
            joints.Add(new FastSpringBoneJoint
            {
                Transform = joint,
                Joint = new BlittableJointMutable
                {
                    radius = spring.m_hitRadius,
                    dragForce = spring.m_dragForce,
                    gravityDir = spring.m_gravityDir,
                    gravityPower = spring.m_gravityPower,
                    stiffnessForce = spring.m_stiffnessForce
                },
                DefaultLocalRotation = localRotations.TryGetValue(joint.transform, out var localRotation)
                    ? localRotation
                    : joint.localRotation,
            });
            foreach (Transform child in joint)
            {
                Traverse(joints, spring, child, localRotations);
            }
        }
    }
}
