using System.Collections;
using System.Collections.Generic;
using Mainframe.Scripts.Game;
using UnityEngine;

public class Ground : MonoBehaviour
{
    Player player;

    public float groundHeight;
    public float groundRight;
    public float screenRight;
    BoxCollider2D collider;

    bool didGenerateGround = false;

    public Obstacle boxTemplate;

    [Header("Génération des plateformes")]
    [Range(0.1f, 1f)]
    public float heightSafetyFactor = 0.7f;

    [Range(0.1f, 1f)]
    public float startHeightFactor = 0.4f;

    [Range(0.1f, 1f)]
    public float speedSafetyFactor = 0.7f;

    bool isInitialized = false;

    void EnsureInitialized()
    {
        if (isInitialized)
            return;
        isInitialized = true;

        player = GameObject.Find("Player").GetComponent<Player>();
        collider = GetComponent<BoxCollider2D>();
        screenRight = Camera.main.transform.position.x * 2;
        groundHeight = ComputeGroundHeight();
    }

    float ComputeGroundHeight()
    {
        if (collider == null)
            collider = GetComponent<BoxCollider2D>();

        float top = collider.offset.y + collider.size.y / 2;
        return transform.position.y + top * transform.lossyScale.y;
    }

    void Update()
    {
        if (!Game.IsInMicrogame())
            return;

        EnsureInitialized();
        groundHeight = ComputeGroundHeight();
    }

    private void FixedUpdate()
    {
        if (!Game.IsInMicrogame())
            return;

        EnsureInitialized();

        Vector2 pos = transform.position;
        pos.x -= player.velocity.x * Time.fixedDeltaTime;

        groundRight = transform.position.x + (collider.size.x / 2);

        if (groundRight < 0)
        {
            Destroy(gameObject);
            return;
        }

        if (!didGenerateGround)
        {
            if (groundRight < screenRight)
            {
                didGenerateGround = true;
                generateGround();
            }
        }

        transform.position = pos;
    }

    float JumpHeightAt(float speedRatio)
    {
        float speedAfterHold = player.jumpVelocity * player.jumpEndVelocityMultiplier;
        float absGravity = Mathf.Max(Mathf.Abs(player.gravity), 0.01f);

        return player.jumpVelocity * player.holdJumpTimeAtMaxSpeed * Mathf.Clamp01(speedRatio)
               + speedAfterHold * speedAfterHold / (2f * absGravity);
    }

    void generateGround()
    {
        GameObject go = Instantiate(gameObject);
        BoxCollider2D goCollider = go.GetComponent<BoxCollider2D>();
        Vector2 pos;

        float speedRatio = Mathf.Clamp01(player.velocity.x / Mathf.Max(player.maxXVelocity, 0.01f));
        float safeSpeedRatio = speedRatio * speedSafetyFactor;
        float heightFactor = Mathf.Lerp(startHeightFactor, heightSafetyFactor, speedRatio);
        float maxY = groundHeight + JumpHeightAt(safeSpeedRatio) * heightFactor;
        float minY = Mathf.Min(1f, maxY);
        float actualY = Random.Range(minY, maxY);

        pos.y = actualY - goCollider.size.y / 2;
        if (pos.y > 2.7f)
            pos.y = 2.7f;

        float totalTime = player.TimeToApex + player.FallTime(maxY - actualY);
        float maxX = totalTime * player.velocity.x;
        maxX *= 0.7f;
        maxX += groundRight;
        float minX = screenRight + 5;
        float actualX = Random.Range(minX, maxX);

        pos.x = actualX + goCollider.size.x / 2;
        go.transform.position = pos;

        Ground goGround = go.GetComponent<Ground>();
        goGround.groundHeight = goGround.ComputeGroundHeight();

        int obstacleNum = Random.Range(0, 4);
        for (int i=0; i<obstacleNum; i++)
        {
            GameObject box = Instantiate(boxTemplate.gameObject);
            float y = goGround.groundHeight;
            float halfWidth = goCollider.size.x / 2 - 1;
            float left = go.transform.position.x - halfWidth;
            float right = go.transform.position.x + halfWidth;
            float x = Random.Range(left, right);
            Vector2 boxPos = new Vector2(x, y);
            box.transform.position = boxPos;
        }
    }
}