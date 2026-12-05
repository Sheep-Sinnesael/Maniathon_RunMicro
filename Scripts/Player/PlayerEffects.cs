using Mainframe.Scripts.Game;
using UnityEngine;

public class PlayerEffects : MonoBehaviour
{
    public Player player;
    public Transform visual;
    public Transform squashRoot;

    public float maxUpAngle = 20f;
    public float maxDownAngle = 30f;
    public float velocityForMaxTilt = 20f;
    public float tiltSpeed = 12f;

    public float minAmplitude = 0.03f;
    public float maxAmplitude = 0.15f;
    public float minFrequency = 12f;
    public float maxFrequency = 35f;
    public float horizontalFactor = 0.2f;
    public float pixelStep = 0f;
    public float vibrationFade = 15f;

    public float maxLandingSquash = 0.35f;
    public float jumpStretch = 0.15f;
    public float widthFactor = 0.6f;
    public float stiffness = 250f;
    public float damping = 16f;

    public float minLandingSpeed = 5f;
    public float hardLandingSpeed = 40f;

    public ParticleSystem dustTrail;
    public ParticleSystem landingBurst;
    public ParticleSystem jumpPuff;
    public float minDustRate = 4f;
    public float maxDustRate = 40f;
    public float driftFactor = 1f;
    public int minLandingParticles = 4;
    public int maxLandingParticles = 18;
    public int jumpParticles = 5;

    float currentTilt;

    Vector3 vibrationBase;
    bool vibrationInitialized;
    float vibrationPhase;
    float vibrationStrength;

    Vector3 baseScale;
    bool scaleInitialized;
    float squash;
    float squashVelocity;

    bool stateInitialized;
    bool wasGrounded;
    bool wasHoldingJump;
    float lastAirVelocityY;

    float SpeedRatio
    {
        get { return Mathf.Clamp01(player.velocity.x / Mathf.Max(player.maxXVelocity, 0.01f)); }
    }

    void LateUpdate()
    {
        if (!Game.IsInMicrogame())
            return;

        if (!FindPlayer())
            return;

        DetectJumpAndLanding();

        UpdateTilt();
        UpdateVibration();
        UpdateSquash();
        UpdateParticles();
    }

    bool FindPlayer()
    {
        if (player == null)
        {
            GameObject playerObject = GameObject.Find("Player");
            if (playerObject != null)
                player = playerObject.GetComponent<Player>();
        }

        return player != null;
    }

    bool IsValidTarget(Transform target)
    {
        return target != null && target != player.transform;
    }

    void DetectJumpAndLanding()
    {
        if (!stateInitialized)
        {
            wasGrounded = player.isGrounded;
            wasHoldingJump = player.isHoldingJump;
            stateInitialized = true;
        }

        bool jumped = (player.isHoldingJump && !wasHoldingJump)
                      || (wasGrounded && !player.isGrounded && player.velocity.y > 0.1f);
        bool landed = !wasGrounded && player.isGrounded;

        if (jumped)
            OnJumped();

        if (landed)
            OnLanded(Mathf.Abs(lastAirVelocityY));

        if (!player.isGrounded)
            lastAirVelocityY = player.velocity.y;

        wasGrounded = player.isGrounded;
        wasHoldingJump = player.isHoldingJump;
    }

    void OnJumped()
    {
        squash = -jumpStretch;
        squashVelocity = 0f;

        if (jumpPuff != null)
            jumpPuff.Emit(jumpParticles);
    }

    void OnLanded(float impactSpeed)
    {
        if (impactSpeed < minLandingSpeed)
            return;

        float t = Mathf.Clamp01(impactSpeed / Mathf.Max(hardLandingSpeed, 0.01f));

        squash = maxLandingSquash * t;
        squashVelocity = 0f;

        if (landingBurst != null)
            landingBurst.Emit(Mathf.RoundToInt(Mathf.Lerp(minLandingParticles, maxLandingParticles, t)));
    }

    void UpdateTilt()
    {
        if (!IsValidTarget(visual))
            return;

        float targetAngle = 0f;
        if (!player.isGrounded)
        {
            float t = Mathf.Clamp(player.velocity.y / Mathf.Max(velocityForMaxTilt, 0.01f), -1f, 1f);
            targetAngle = t >= 0f ? t * maxUpAngle : t * maxDownAngle;
        }

        float k = 1f - Mathf.Exp(-tiltSpeed * Time.deltaTime);
        currentTilt = Mathf.Lerp(currentTilt, targetAngle, k);
        visual.localRotation = Quaternion.Euler(0f, 0f, currentTilt);
    }

    void UpdateVibration()
    {
        if (!IsValidTarget(visual))
            return;

        if (!vibrationInitialized)
        {
            vibrationBase = visual.localPosition;
            vibrationInitialized = true;
        }

        bool vibrating = player.isGrounded && !player.isDead;
        float k = 1f - Mathf.Exp(-vibrationFade * Time.deltaTime);
        vibrationStrength = Mathf.Lerp(vibrationStrength, vibrating ? 1f : 0f, k);

        float speedRatio = SpeedRatio;
        float amplitude = Mathf.Lerp(minAmplitude, maxAmplitude, speedRatio) * vibrationStrength;
        float frequency = Mathf.Lerp(minFrequency, maxFrequency, speedRatio);
        vibrationPhase += frequency * Time.deltaTime;

        float noiseY = Mathf.PerlinNoise(vibrationPhase, 0.5f) * 2f - 1f;
        float noiseX = Mathf.PerlinNoise(vibrationPhase, 7.3f) * 2f - 1f;
        Vector3 offset = new Vector3(noiseX * horizontalFactor, noiseY, 0f) * amplitude;

        if (pixelStep > 0f)
        {
            offset.x = Mathf.Round(offset.x / pixelStep) * pixelStep;
            offset.y = Mathf.Round(offset.y / pixelStep) * pixelStep;
        }

        visual.localPosition = vibrationBase + offset;
    }

    void UpdateSquash()
    {
        float dt = Mathf.Min(Time.deltaTime, 0.033f);
        squashVelocity += (-stiffness * squash - damping * squashVelocity) * dt;
        squash += squashVelocity * dt;

        if (!IsValidTarget(squashRoot))
            return;

        if (!scaleInitialized)
        {
            baseScale = squashRoot.localScale;
            scaleInitialized = true;
        }

        squashRoot.localScale = new Vector3(
            baseScale.x * (1f + squash * widthFactor),
            baseScale.y * (1f - squash),
            baseScale.z);
    }

    void UpdateParticles()
    {
        float drift = -player.velocity.x * driftFactor;
        SetDrift(dustTrail, drift);
        SetDrift(landingBurst, drift);
        SetDrift(jumpPuff, drift);

        if (dustTrail != null)
        {
            bool emitting = player.isGrounded && !player.isDead;
            ParticleSystem.EmissionModule emission = dustTrail.emission;
            emission.rateOverTime = emitting ? Mathf.Lerp(minDustRate, maxDustRate, SpeedRatio) : 0f;
        }
    }

    void SetDrift(ParticleSystem system, float speedX)
    {
        if (system == null)
            return;

        ParticleSystem.VelocityOverLifetimeModule velocity = system.velocityOverLifetime;
        velocity.enabled = true;
        velocity.space = ParticleSystemSimulationSpace.World;
        velocity.x = speedX;
    }
}