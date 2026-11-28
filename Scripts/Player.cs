using Mainframe.Scripts.Game;
using UnityEngine;
using UnityEngine.Serialization;

/// <summary>
/// Controller du runner : le personnage court tout seul (accélération automatique)
/// et le joueur ne contrôle que le saut (appui maintenu = saut plus haut).
///
/// Organisation du fichier :
///   1. RÉGLAGES   -> tout ce que vous pouvez ajuster dans l'inspecteur
///   2. ÉTAT       -> valeurs modifiées par le script (lues par d'autres scripts)
///   3. LOGIQUE    -> Update (entrées) puis FixedUpdate (physique), découpés en petites méthodes
/// </summary>
public class Player : MonoBehaviour
{
    // =====================================================================
    // 1. RÉGLAGES (à ajuster dans l'inspecteur)
    // =====================================================================

    [Header("Course")]
    [Tooltip("Vitesse horizontale au début de la partie.")]
    public float startXVelocity = 20;

    [Tooltip("Vitesse plancher : un obstacle ne peut pas ralentir le personnage en dessous. Mettre 0 pour désactiver.")]
    public float minXVelocity = 0;

    [Tooltip("Vitesse horizontale maximale.")]
    public float maxXVelocity = 100;

    [Tooltip("Accélération à vitesse nulle. Elle diminue linéairement jusqu'à 0 quand on approche de la vitesse max.")]
    public float maxAcceleration = 10;

    [Tooltip("Facteur appliqué à la vitesse quand on percute un obstacle (0.7 = on perd 30 %).")]
    [Range(0f, 1f)]
    public float obstacleSpeedMultiplier = 0.7f;

    [Header("Saut")]
    [Tooltip("Vitesse verticale au moment du saut.")]
    public float jumpVelocity = 20;

    [Tooltip("Gravité, à régler en NÉGATIF. Elle ne s'applique qu'une fois la touche relâchée (ou le temps de maintien écoulé).")]
    public float gravity = -50;

    [Tooltip("Multiplicateur de gravité pendant la DESCENTE. 1 = symétrique à la montée ; 1.5 à 2.5 = saut plus sec, moins flottant.")]
    [Min(1f)]
    public float fallGravityMultiplier = 1.8f;

    [Tooltip("Vitesse de chute maximale (valeur positive). Évite aussi de traverser le sol à très grande vitesse.")]
    public float maxFallSpeed = 80;

    [Tooltip("Appliqué UNE fois à la vitesse verticale quand le maintien du saut s'arrête (relâché ou temps écoulé). " +
             "1 = aucun effet ; 0.5 = la montée est freinée de moitié, ce qui supprime le « glissement » au sommet.")]
    [Range(0f, 1f)]
    public float jumpEndVelocityMultiplier = 1f;

    [Tooltip("Durée max pendant laquelle maintenir la touche prolonge la montée, À VITESSE MAXIMALE. " +
             "À vitesse plus basse, cette durée est réduite proportionnellement.")]
    [FormerlySerializedAs("maxMaxHoldJumpTime")]
    public float holdJumpTimeAtMaxSpeed = 0.4f;

    [Tooltip("Tolérance : on peut sauter tant qu'on est à moins de cette distance verticale du dernier sol touché.")]
    [FormerlySerializedAs("jumpGroundThreshold")]
    public float jumpGraceDistance = 1;

    [Header("Détection")]
    public LayerMask groundLayerMask;
    public LayerMask obstacleLayerMask;

    [Tooltip("Décalage horizontal des rayons de pied : en avant pour l'atterrissage, en arrière pour détecter la perte du sol.")]
    public float footOffsetX = 0.7f;

    [Tooltip("Sous cette hauteur, le personnage est considéré comme tombé dans le vide.")]
    public float killHeight = -20;

    // =====================================================================
    // 2. ÉTAT (modifié par le script, visible dans l'inspecteur pour le debug)
    //    Ces champs restent publics car d'autres scripts les lisent probablement.
    // =====================================================================

    [Header("État (géré par le script, pour le debug)")]
    public Vector2 velocity;
    public float distance = 0;
    public float groundHeight = 10;
    public bool isGrounded = false;
    public bool isHoldingJump = false;
    public bool isDead = false;

    // Valeurs internes (non visibles dans l'inspecteur)
    float holdJumpTimer;
    float currentMaxHoldTime;   // durée de maintien autorisée à la vitesse actuelle
    float currentAcceleration;  // accélération appliquée à la vitesse actuelle

    // Lecture seule, pour les scripts externes (ex. Ground.cs). Mêmes noms qu'avant le refactor.
    public float maxHoldJumpTime => currentMaxHoldTime;
    public float acceleration => currentAcceleration;

    // ---- Estimations du saut, pour que Ground.cs génère des plateformes atteignables ----
    // Elles suivent automatiquement les réglages (gravité, multiplicateur de chute, frein de fin de montée...),
    // donc Ground.cs n'a plus à recopier la physique du saut.

    float AbsGravity => Mathf.Abs(gravity);
    float SpeedAfterHold => jumpVelocity * jumpEndVelocityMultiplier;

    /// <summary>Hauteur max d'un saut complet (touche maintenue) à la vitesse actuelle.</summary>
    public float MaxJumpHeight =>
        jumpVelocity * currentMaxHoldTime + SpeedAfterHold * SpeedAfterHold / (2f * AbsGravity);

    /// <summary>Durée de la montée d'un saut complet, jusqu'au sommet.</summary>
    public float TimeToApex => currentMaxHoldTime + SpeedAfterHold / AbsGravity;

    /// <summary>Durée d'une chute depuis une hauteur donnée (tient compte de fallGravityMultiplier).</summary>
    public float FallTime(float height) =>
        Mathf.Sqrt(2f * Mathf.Max(0f, height) / (AbsGravity * fallGravityMultiplier));

    GroundFall fall;
    CameraController cameraController;

    // =====================================================================
    // 3. LOGIQUE
    // =====================================================================

    void Start()
    {
        cameraController = Camera.main.GetComponent<CameraController>();
        currentMaxHoldTime = holdJumpTimeAtMaxSpeed;
        velocity.x = startXVelocity;
    }

    // ---------- Entrées (une fois par frame) ----------

    void Update()
    {
        if (!Game.IsInMicrogame())
            return;

        if (CanJump() && Game.Input.GetButtonPressed())
            StartJump();

        if (Game.Input.GetButtonReleased())
            EndJumpHold();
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
        ReleaseFallingGround();
    }

    /// <summary>Si on était sur un sol qui s'effondre, on s'en détache (et la caméra arrête de trembler).</summary>
    void ReleaseFallingGround()
    {
        if (fall == null)
            return;

        fall.player = null;
        fall = null;
        cameraController.StopShaking();
    }

    // ---------- Physique (pas de temps fixe) ----------

    void FixedUpdate()
    {
        if (!Game.IsInMicrogame() || isDead)
            return;

        float dt = Time.fixedDeltaTime;
        Vector2 pos = transform.position;

        if (pos.y < killHeight)
            isDead = true;

        if (!isGrounded)
            UpdateAirborne(ref pos, dt);

        distance += velocity.x * dt;

        if (isGrounded)
        {
            UpdateRunSpeed(dt);
            CheckGroundLost(pos, dt);
        }

        CheckObstacles(pos, dt);

        transform.position = pos;
    }

    // ----- En l'air -----

    void UpdateAirborne(ref Vector2 pos, float dt)
    {
        UpdateJumpHold(dt);

        pos.y += velocity.y * dt;

        // Tant que la touche est maintenue, pas de gravité : la montée reste à vitesse constante.
        if (!isHoldingJump)
        {
            float appliedGravity = (velocity.y < 0) ? gravity * fallGravityMultiplier : gravity;
            velocity.y = Mathf.Max(velocity.y + appliedGravity * dt, -maxFallSpeed);
        }

        CheckLanding(ref pos, dt);
        CheckWall(pos, dt);
    }

    /// <summary>Coupe le maintien du saut une fois le temps autorisé écoulé.</summary>
    void UpdateJumpHold(float dt)
    {
        if (!isHoldingJump)
            return;

        holdJumpTimer += dt;
        if (holdJumpTimer >= currentMaxHoldTime)
            EndJumpHold();
    }

    /// <summary>Termine le maintien du saut (touche relâchée ou temps écoulé) et freine la montée si réglé.</summary>
    void EndJumpHold()
    {
        if (!isHoldingJump)
            return;

        isHoldingJump = false;
        if (velocity.y > 0)
            velocity.y *= jumpEndVelocityMultiplier;
    }

    /// <summary>Rayon vers le bas depuis le pied avant : si on touche un sol par-dessus, on atterrit.</summary>
    void CheckLanding(ref Vector2 pos, float dt)
    {
        if (velocity.y > 0)
            return; // en montée, on ne peut pas atterrir

        Vector2 origin = new Vector2(pos.x + footOffsetX, pos.y);
        float rayDistance = Mathf.Abs(velocity.y * dt);
        Debug.DrawRay(origin, Vector2.down * rayDistance, Color.red);

        RaycastHit2D hit = Physics2D.Raycast(origin, Vector2.down, rayDistance, groundLayerMask);
        if (hit.collider == null)
            return;

        Ground ground = hit.collider.GetComponent<Ground>();
        if (ground == null || pos.y < ground.groundHeight)
            return;

        // Atterrissage
        groundHeight = ground.groundHeight;
        pos.y = groundHeight;
        velocity.y = 0;
        isGrounded = true;

        // Si le sol est de type "effondrement", la caméra tremble
        fall = ground.GetComponent<GroundFall>();
        if (fall != null)
        {
            fall.player = this;
            cameraController.StartShaking();
        }
    }

    /// <summary>Rayon vers l'avant : si on rentre dans le flanc d'un sol, on perd toute la vitesse.</summary>
    void CheckWall(Vector2 pos, float dt)
    {
        RaycastHit2D hit = Physics2D.Raycast(pos, Vector2.right, velocity.x * dt, groundLayerMask);
        if (hit.collider == null)
            return;

        Ground ground = hit.collider.GetComponent<Ground>();
        if (ground != null && pos.y < ground.groundHeight)
            velocity.x = 0;
    }

    // ----- Au sol -----

    /// <summary>
    /// Accélération automatique. Plus on est rapide, moins on accélère (courbe douce vers la vitesse max),
    /// et plus la touche de saut peut être maintenue longtemps (donc des sauts plus hauts).
    /// </summary>
    void UpdateRunSpeed(float dt)
    {
        float speedRatio = velocity.x / maxXVelocity;               // 0 = à l'arrêt, 1 = vitesse max
        currentAcceleration = maxAcceleration * (1 - speedRatio);
        currentMaxHoldTime = holdJumpTimeAtMaxSpeed * speedRatio;

        velocity.x = Mathf.Min(velocity.x + currentAcceleration * dt, maxXVelocity);
    }

    /// <summary>Rayon de pied arrière : s'il ne touche plus de sol, on commence à tomber.</summary>
    void CheckGroundLost(Vector2 pos, float dt)
    {
        Vector2 origin = new Vector2(pos.x - footOffsetX, pos.y);

        // Sur un sol qui s'effondre, on regarde un peu plus bas pour "suivre" le sol
        float rayDistance = (fall != null) ? Mathf.Abs(fall.fallSpeed) * dt : 0f;
        Debug.DrawRay(origin, Vector2.down * rayDistance, Color.yellow);

        RaycastHit2D hit = Physics2D.Raycast(origin, Vector2.down, rayDistance, groundLayerMask);
        if (hit.collider == null)
            isGrounded = false;
    }

    // ----- Obstacles -----

    void CheckObstacles(Vector2 pos, float dt)
    {
        // Collision frontale d'abord ; si elle touche, on ne teste pas la verticale (évite une double pénalité)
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