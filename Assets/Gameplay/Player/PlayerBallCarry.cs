using UnityEngine;
using Unity.Netcode;
using CapsuleArena.Core.Networking.Runtime;
using Gameplay.Match;

[RequireComponent(typeof(PlayerInputHandler))]
[RequireComponent(typeof(PlayerMotor))]
public sealed class PlayerBallCarry : MonoBehaviour
{
    public const float SafeHoldSeconds = 2f;
    public const float ExplodeHoldSeconds = 2.5f;
    public const float CooldownSeconds = 5f;

    [SerializeField] private Transform holdPoint;
    [SerializeField] private float holdForward = 1.15f;
    [SerializeField] private float holdHeight = 0.7f;
    [SerializeField] private float overholdLaunch = 16f;

    private PlayerInputHandler _input;
    private PlayerMotor _motor;
    private Rigidbody _rb;
    private BallController _held;
    private HitType _heldWith;
    private Vector3 _throwDir = Vector3.forward;
    private float _throwSpeed = 12f;
    private float _holdStart = -999f;
    private float _readyAt;
    private Collider _playerCol;
    private Collider _ballCol;
    private GameStateManager _gsm;
    private bool _watchRemoteRelease;

    public bool CanGrab => _held == null && Time.time >= _readyAt;
    public bool IsHolding => _held != null;
    public Transform HoldAnchor => holdPoint != null ? holdPoint : transform;

    private void Awake()
    {
        _input = GetComponent<PlayerInputHandler>();
        _motor = GetComponent<PlayerMotor>();
        _rb = GetComponent<Rigidbody>();
        _playerCol = FindSolidCollider();
        if (holdPoint == null)
        {
            var go = new GameObject("BallHoldPoint");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(0f, holdHeight, holdForward);
            holdPoint = go.transform;
        }
    }

    public bool WantsGrab(HitType type)
    {
        if (_input == null)
            return false;
        if (type == HitType.Strong)
            return _input.HitStrongHeld;
        return _input.HitLightHeld;
    }

    public void NotifyGrabIntent(HitType type)
    {
        var nm = NetworkManager.Singleton;
        if (nm == null || !nm.IsListening || nm.IsServer)
            return;
        _watchRemoteRelease = true;
        _heldWith = type;
        _holdStart = Time.time;
    }

    public bool BeginCarry(BallController ball, HitType type, Vector3 throwDir, float throwSpeed)
    {
        if (ball == null || !CanGrab)
            return false;

        _held = ball;
        _heldWith = type;
        _throwDir = throwDir.sqrMagnitude > 0.0001f ? throwDir.normalized : transform.forward;
        _throwSpeed = throwSpeed;
        _holdStart = Time.time;
        _watchRemoteRelease = false;
        _ballCol = ball.GetComponent<Collider>();
        if (_playerCol != null && _ballCol != null)
            Physics.IgnoreCollision(_playerCol, _ballCol, true);
        return true;
    }

    public void ReleaseWithoutThrow()
    {
        EndCarry(false, Vector3.zero, 0f, applyCooldown: false);
    }

    public void NetworkReleaseThrow()
    {
        if (_held == null)
            return;
        EndCarry(true, _throwDir, _throwSpeed);
    }

    private void Update()
    {
        if (_gsm == null)
            _gsm = FindFirstObjectByType<GameStateManager>();
        if (_gsm != null && _gsm.IsPaused)
        {
            if (_held != null)
                EndCarry(false, Vector3.zero, 0f, applyCooldown: false);
            _watchRemoteRelease = false;
            return;
        }

        if (_watchRemoteRelease && _held == null)
        {
            if (!WantsGrab(_heldWith))
            {
                _watchRemoteRelease = false;
                if (NetworkMatchBootstrapOnline.Instance != null)
                    NetworkMatchBootstrapOnline.Instance.RequestBallCarryRelease();
            }
            return;
        }

        if (_held == null)
            return;

        float heldFor = Time.time - _holdStart;
        if (heldFor >= ExplodeHoldSeconds)
        {
            OverholdExplode();
            return;
        }

        if (HasLocalHoldInput() && !WantsGrab(_heldWith))
            EndCarry(true, _throwDir, _throwSpeed);
    }

    private void FixedUpdate()
    {
        if (_held == null || holdPoint == null)
            return;
        _held.FollowCarry(holdPoint.position);
    }

    private bool HasLocalHoldInput()
    {
        var nm = NetworkManager.Singleton;
        if (nm == null || !nm.IsListening)
            return true;
        var no = GetComponentInParent<NetworkObject>();
        if (no == null)
            return true;
        return no.IsOwner;
    }

    private Collider FindSolidCollider()
    {
        var cols = GetComponentsInChildren<Collider>(true);
        for (int i = 0; i < cols.Length; i++)
        {
            if (cols[i] != null && cols[i].enabled && !cols[i].isTrigger)
                return cols[i];
        }

        return GetComponent<Collider>();
    }

    private void OverholdExplode()
    {
        var ball = _held;
        Vector3 pos = ball != null ? ball.transform.position : transform.position;
        EndCarry(false, Vector3.zero, 0f);

        var hazard = ball != null ? ball.GetComponent<Gameplay.Match.Hazards.ArenaHazardBallDriver>() : null;
        if (hazard != null)
            hazard.ExplodeAt(pos);
        else if (ball != null)
            Gameplay.Match.Hazards.ArenaHazardBallDriver.PlayExplosionOnly(pos);

        if (_rb != null && !_rb.isKinematic)
        {
            Vector3 dir = Random.onUnitSphere;
            dir.y = Mathf.Abs(dir.y) + 0.35f;
            if (dir.sqrMagnitude < 0.0001f)
                dir = Vector3.up;
            dir.Normalize();
            _rb.AddForce(dir * overholdLaunch, ForceMode.VelocityChange);
        }
    }

    private void EndCarry(bool throwBall, Vector3 dir, float speed, bool applyCooldown = true)
    {
        var ball = _held;
        _held = null;
        _watchRemoteRelease = false;
        if (applyCooldown)
            _readyAt = Time.time + CooldownSeconds;

        if (_playerCol != null && _ballCol != null)
            Physics.IgnoreCollision(_playerCol, _ballCol, false);
        _ballCol = null;

        if (ball != null)
            ball.EndCarry(throwBall, dir, speed, _heldWith, _motor);
    }

    private void OnDisable()
    {
        if (_held != null)
            EndCarry(false, Vector3.zero, 0f, applyCooldown: false);
        _watchRemoteRelease = false;
    }
}
