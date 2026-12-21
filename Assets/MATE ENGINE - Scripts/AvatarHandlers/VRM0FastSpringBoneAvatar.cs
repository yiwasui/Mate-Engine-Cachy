using System.Collections.Generic;
using UnityEngine;
using UniGLTF.SpringBoneJobs;
using UniGLTF.SpringBoneJobs.Blittables;
using UniGLTF.SpringBoneJobs.InputPorts;
using VRM;
using VRM.SpringBoneJobs;

/// <summary>
/// Moves the legacy VRM 0.x spring bones of one avatar onto the batched
/// FastSpringBone job pipeline. VRMSpringBone.LateUpdate is disabled (Manual)
/// while this component is enabled, so the per-frame simulation runs on Job
/// workers in a single batched job instead of on the Unity main thread.
/// </summary>
[DefaultExecutionOrder(10999)]
public class VRM0FastSpringBoneAvatar : MonoBehaviour
{
    private readonly Dictionary<Transform, Quaternion> _initialLocalRotations = new();
    private FastSpringBoneBuffer _buffer;
    private VRM.SpringBoneJobs.FastSpringBoneService _service;
    private VRMSpringBone[] _springBones;
    private VRMSpringBone _primarySpring;
    private bool _registered;
    private bool _initialStatesCaptured;
    private Vector3 _lastExternalForce;
    private bool _forceDirty = true;
    private bool _runtimeScalingSupport;

    public bool IsFastActive => _registered;

    void OnEnable()
    {
        Register();
    }

    void OnDisable()
    {
        Unregister();
    }

    void OnDestroy()
    {
        Unregister();
    }

    public void Register()
    {
        if (_registered) return;
        if (System.Environment.GetEnvironmentVariable("MATE_LEGACY_SPRINGBONE") == "1") return;
        _springBones = GetComponentsInChildren<VRMSpringBone>(true);
        if (_springBones == null || _springBones.Length == 0)
        {
            _springBones = null;
            return;
        }
        _primarySpring = _springBones[0];

        if (!_initialStatesCaptured)
        {
            foreach (var kv in FastSpringBoneReplacer.CaptureLocalRotations(gameObject))
                _initialLocalRotations[kv.Key] = kv.Value;
            _initialStatesCaptured = true;
        }

        _runtimeScalingSupport = true;
        foreach (var sb in _springBones)
        {
            if (sb == null) continue;
            sb.m_updateType = VRMSpringBone.SpringBoneUpdateType.Manual;
            if (!sb.UseRuntimeScalingSupport) _runtimeScalingSupport = false;
        }

        _service = VRM.SpringBoneJobs.FastSpringBoneService.Instance;
        CreateAndRegisterBuffer();
        _registered = true;
        _forceDirty = true;
    }

    void CreateAndRegisterBuffer()
    {
        _buffer = FastSpringBoneReplacer.MakeBufferAsync(gameObject, null, default, _initialLocalRotations)
            .GetAwaiter().GetResult();
        _service.BufferCombiner.Register(_buffer);
    }

    void UnregisterBuffer()
    {
        if (_buffer == null) return;
        if (_service != null) _service.BufferCombiner.Unregister(_buffer);
        _buffer.Dispose();
        _buffer = null;
    }

    public void Unregister()
    {
        if (!_registered)
        {
            UnregisterBuffer();
            return;
        }
        _registered = false;
        UnregisterBuffer();

        // Fall back to the legacy main-thread update if this avatar gets disabled
        // or destroyed without being re-registered.
        var springBones = _springBones != null ? _springBones : GetComponentsInChildren<VRMSpringBone>(true);
        foreach (var sb in springBones)
        {
            if (sb != null) sb.m_updateType = VRMSpringBone.SpringBoneUpdateType.LateUpdate;
        }
    }

    /// <summary>
    /// Rebuild the batched buffer after ColliderGroups or the spring hierarchy
    /// changed at runtime (e.g. the big-screen touch collider).
    /// </summary>
    public void Rebuild()
    {
        if (!_registered || _service == null) return;
        UnregisterBuffer();
        CreateAndRegisterBuffer();
        _forceDirty = true;
    }

    void LateUpdate()
    {
        // AvatarGravityController writes ExternalForce on the VRMSpringBone
        // components during Update. FastSpringBone applies it per model, so sync
        // it here (execution order 10999 runs before FastSpringBoneService's 11000).
        if (!_registered || _buffer == null || _service == null) return;
        var combined = _service.BufferCombiner.Combined;
        if (combined == null) return;

        if (_primarySpring == null) return;
        var force = _primarySpring.ExternalForce;
        if (!_forceDirty && force == _lastExternalForce) return;
        _lastExternalForce = force;
        _forceDirty = false;

        combined.SetModelLevel(transform, new BlittableModelLevel
        {
            ExternalForce = force,
            StopSpringBoneWriteback = false,
            SupportsScalingAtRuntime = _runtimeScalingSupport,
        });
    }
}
