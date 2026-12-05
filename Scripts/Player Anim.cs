using Mainframe.Scripts.Game;
using UnityEngine;

public class PlayerAnim : MonoBehaviour
{
    public Player player;
    public Transform visual;

    public float maxUpAngle = 20f;
    public float maxDownAngle = 30f;
    public float velocityForMaxTilt = 20f;
    public float tiltSpeed = 12f;

    float currentAngle;

    void Update()
    {
        if (!Game.IsInMicrogame())
            return;

        if (player == null)
        {
            GameObject playerObject = GameObject.Find("Player");
            if (playerObject == null)
                return;

            player = playerObject.GetComponent<Player>();
            if (player == null)
                return;
        }

        if (visual == null)
            visual = transform;

        float targetAngle = 0f;
        if (!player.isGrounded)
        {
            float t = Mathf.Clamp(player.velocity.y / Mathf.Max(velocityForMaxTilt, 0.01f), -1f, 1f);
            targetAngle = t >= 0f ? t * maxUpAngle : t * maxDownAngle;
        }

        float k = 1f - Mathf.Exp(-tiltSpeed * Time.deltaTime);
        currentAngle = Mathf.Lerp(currentAngle, targetAngle, k);
        visual.localRotation = Quaternion.Euler(0f, 0f, currentAngle);
    }
}