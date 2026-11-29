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

    private void Start()
    {
        player = GameObject.Find("Player").GetComponent<Player>();

        collider = GetComponent<BoxCollider2D>();
        screenRight = Camera.main.transform.position.x * 2;
        groundHeight = ComputeGroundHeight();
    }

    /// <summary>Hauteur réelle du dessus du sol, en tenant compte de l'offset et de l'échelle du collider.</summary>
    float ComputeGroundHeight()
    {
        // Un sol tout juste généré n'a pas encore exécuté Start : on récupère le collider au besoin
        if (collider == null)
            collider = GetComponent<BoxCollider2D>();

        float top = collider.offset.y + collider.size.y / 2;
        return transform.position.y + top * transform.lossyScale.y;
    }

    void Update()
    {
        if (!Game.IsInMicrogame())
            return;
        
        groundHeight = ComputeGroundHeight();
    }

    private void FixedUpdate()
    {
        if (!Game.IsInMicrogame())
            return;
        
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

    void generateGround()
    {
        GameObject go = Instantiate(gameObject);
        BoxCollider2D goCollider = go.GetComponent<BoxCollider2D>();
        Vector2 pos;

        // --- Hauteur de la prochaine plateforme ---
        // Au maximum 70 % de la hauteur d'un saut complet (marge de sécurité).
        float minY = 1;
        float maxY = groundHeight + player.MaxJumpHeight * 0.7f;
        maxY = Mathf.Max(maxY, minY);
        float actualY = Random.Range(minY, maxY);

        pos.y = actualY - goCollider.size.y / 2;
        if (pos.y > 2.7f)
            pos.y = 2.7f;

        // --- Distance horizontale maximale franchissable ---
        // Temps de montée + temps de chute, multiplié par la vitesse, avec 30 % de marge.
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


        GroundFall fall = go.GetComponent<GroundFall>();
        if (fall != null)
        {
            Destroy(fall);
            fall = null;
        }

        if (Random.Range(0,3) == 0)
        {
            fall = go.AddComponent<GroundFall>();
            fall.fallSpeed = Random.Range(1.0f, 3.0f);
        }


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

            if (fall != null)
            {
                Obstacle o = box.GetComponent<Obstacle>();
                fall.obstacles.Add(o);
            }
        }
    }

}