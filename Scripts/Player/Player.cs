using Mainframe.Scripts.Game;
using Microgames.MPM_Drive;
using UnityEngine;
using UnityEngine.Serialization;

public class Player : MonoBehaviour
{
    public float startXVelocity = 20;
    public float minXVelocity = 0;
    public float maxXVelocity = 100;
    public float maxAcceleration = 10;
    [Range(0f, 1f)]
    public float obstacleSpeedMultiplier = 0.7f;
    public float jumpVelocity = 20;
    public float gravity = -50;
    [Min(1f)]
    public float fallGravityMultiplier = 1.8f;
    public float maxFallSpeed = 80;
    [Range(0f, 1f)]
    public float jumpEndVelocityMultiplier = 1f;
    public float holdJumpTimeAtMaxSpeed = 0.4f;
    public float jumpGraceDistance = 1;
    public LayerMask groundLayerMask;
    public LayerMask obstacleLayerMask;
    public float footOffsetX = 0.7f;
    public float killHeight = -20;
    public Vector2 velocity;
    public float distance = 0;
    public float groundHeight = 10;
    public bool isGrounded = false;
    public bool isHoldingJump = false;
    public bool isDead = false;
    float holdJumpTimer;
    float currentMaxHoldTime;  
    float currentAcceleration; 
    float AbsGravity => Mathf.Max(Mathf.Abs(gravity), 0.01f);
    float SpeedAfterHold => jumpVelocity * jumpEndVelocityMultiplier;
    public float MaxJumpHeight =>
        jumpVelocity * currentMaxHoldTime + SpeedAfterHold * SpeedAfterHold / (2f * AbsGravity);
    public float TimeToApex => currentMaxHoldTime + SpeedAfterHold / AbsGravity;
    public float FallTime(float height) =>
        Mathf.Sqrt(2f * Mathf.Max(0f, height) / (AbsGravity * fallGravityMultiplier));
    public MPM_DriveMicrogame Microgame;

    public AudioSource JumpSFX;
    public AudioSource LandSFX;

    
    void Start()
    {
        currentMaxHoldTime = holdJumpTimeAtMaxSpeed;
        velocity.x = startXVelocity;
    }


    void Update()
    {
        if (!Game.IsInMicrogame())
            return;

        if (CanJump() && Game.Input.GetButtonPressed())
        {
            StartJump();
        }

        if (Game.Input.GetButtonReleased())
        {
            EndJumpHold();
        }
    }

    bool CanJump()
    {
        float distanceToGround = Mathf.Abs(transform.position.y - groundHeight);
        return isGrounded || distanceToGround <= jumpGraceDistance;
    }

    void StartJump()
    {
        isGrounded = false;
        velocity.y = jumpVelocity;
        isHoldingJump = true;
        holdJumpTimer = 0f;
        JumpSFX.Play();
    }
    

    void FixedUpdate()
    {
        if (!Game.IsInMicrogame() || isDead)
        {
            return;
        }
        float dt = Time.fixedDeltaTime;
        Vector2 pos = transform.position;

        if (pos.y < killHeight)
        {
            isDead = true;
        }

        if (!isGrounded)
        {
            UpdateAirborne(ref pos, dt);
        }

        distance += velocity.x * dt;

        if (isGrounded)
        {
            UpdateRunSpeed(dt);
            CheckGroundLost(pos, dt);
        }

        CheckObstacles(pos, dt);
        transform.position = pos;
    }

    void UpdateAirborne(ref Vector2 pos, float dt)
    {
        UpdateJumpHold(dt);
        pos.y += velocity.y * dt;

        if (!isHoldingJump)
        {
            float appliedGravity = (velocity.y < 0) ? gravity * fallGravityMultiplier : gravity;
            velocity.y = Mathf.Max(velocity.y + appliedGravity * dt, -maxFallSpeed);
        }
        CheckLanding(ref pos, dt);
        CheckWall(pos, dt);
    }

    void UpdateJumpHold(float dt)
    {
        if (!isHoldingJump)
            return;

        holdJumpTimer += dt;
        if (holdJumpTimer >= currentMaxHoldTime)
        {
            EndJumpHold();
        }
    }

    void EndJumpHold()
    {
        if (!isHoldingJump)
            return;

        isHoldingJump = false;
        {
            if (velocity.y > 0)
                velocity.y *= jumpEndVelocityMultiplier;
        }
    }

    void CheckLanding(ref Vector2 pos, float dt)
    {
        if (velocity.y > 0)
            return;

        Vector2 origin = new Vector2(pos.x + footOffsetX, pos.y);
        float rayDistance = Mathf.Abs(velocity.y * dt);
        Debug.DrawRay(origin, Vector2.down * rayDistance, Color.red);

        RaycastHit2D hit = Physics2D.Raycast(origin, Vector2.down, rayDistance, groundLayerMask);
        if (hit.collider == null)
            return;

        Ground ground = hit.collider.GetComponent<Ground>();
        if (ground == null || pos.y < ground.groundHeight)
            return;

        groundHeight = ground.groundHeight;
        pos.y = groundHeight;
        velocity.y = 0;
        isGrounded = true;
        LandSFX.Play();
    }

    void CheckWall(Vector2 pos, float dt)
    {
        RaycastHit2D hit = Physics2D.Raycast(pos, Vector2.right, velocity.x * dt, groundLayerMask);
        if (hit.collider == null)
            return;

        Ground ground = hit.collider.GetComponent<Ground>();
        if (ground != null && pos.y < ground.groundHeight)
        {
            velocity.x = 0;
        }
    }

    void UpdateRunSpeed(float dt)
    {
        float speedRatio = velocity.x / maxXVelocity;              
        currentAcceleration = maxAcceleration * (1 - speedRatio);
        currentMaxHoldTime = holdJumpTimeAtMaxSpeed * speedRatio;

        velocity.x = Mathf.Min(velocity.x + currentAcceleration * dt, maxXVelocity);
    }
    
    void CheckGroundLost(Vector2 pos, float dt)
    {
        Vector2 origin = new Vector2(pos.x - footOffsetX, pos.y);

        float rayDistance = 0f;
        Debug.DrawRay(origin, Vector2.down * rayDistance, Color.yellow);

        RaycastHit2D hit = Physics2D.Raycast(origin, Vector2.down, rayDistance, groundLayerMask);
        if (hit.collider == null)
        {
            isGrounded = false;
        }
    }
    

    void CheckObstacles(Vector2 pos, float dt)
    {
        if (TryHitObstacle(pos, Vector2.right, velocity.x * dt))
            return;

        Vector2 verticalDirection = (velocity.y >= 0) ? Vector2.up : Vector2.down;
        TryHitObstacle(pos, verticalDirection, Mathf.Abs(velocity.y * dt));
    }

    bool TryHitObstacle(Vector2 origin, Vector2 direction, float rayDistance)
    {
        RaycastHit2D hit = Physics2D.Raycast(origin, direction, rayDistance, obstacleLayerMask);
        if (hit.collider == null)
            return false;

        Obstacle obstacle = hit.collider.GetComponent<Obstacle>();
        if (obstacle == null)
            return false;

        OnObstacleHit(obstacle);
        return true;
    }
    void OnObstacleHit(Obstacle obstacle)
    {
        Destroy(obstacle.gameObject);
        velocity.x = Mathf.Max(velocity.x * obstacleSpeedMultiplier, minXVelocity);
    }
}
