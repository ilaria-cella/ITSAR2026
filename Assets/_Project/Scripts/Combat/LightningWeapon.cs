using System.Collections.Generic; // Hashset
using UnityEngine;

/// <summary>
/// Arma fulmine: fa cadere un fulmine dal cielo sul bersaglio più vicino con danno pieno,
/// danneggia per metà danno i nemici entro 2 metri e mostra un cerchio giallo a terra.
/// </summary>
public class LightningWeapon : Weapon
{ 
    [Header("Impostazioni Fulmine")]
    [SerializeField, Tooltip("Raggio dell'esplosione elettrica attorno al nemico colpito")]
    private float splashRadius = 2f; // Raggio 2m

    [SerializeField, Range(0f, 1f), Tooltip("Moltiplicatore danno per i nemici vicini (0.5 = metà danno)")] // Slider 0-1
    private float splashDamageMultiplier = 0.5f; // Metà danno

    [SerializeField, Tooltip("Layer dei nemici da colpire ad area")] 
    private LayerMask enemyMask; // Layer nemici

    [Header("Effetto Visivo - Fulmine dal Cielo")]
    [SerializeField] private LineRenderer boltRenderer; // Linea fulmine
    [SerializeField, Tooltip("Altezza nel cielo (in metri) da cui cade il fulmine")] 
    private float skyHeight = 12f; // Altezza cielo
    [SerializeField, Tooltip("Leggera inclinazione casuale del fulmine nel cielo")]
    private float skyHorizontalOffset = 1.5f; // Scostamento cielo
    [SerializeField] private float boltDuration = 0.14f; // Durata lampo
    [SerializeField, Tooltip("Numero di segmenti del fulmine")] private int boltSegments = 8; // Pezzi fulmine
    [SerializeField, Tooltip("Quanto oscilla a zig-zag il fulmine")] private float jaggedness = 0.35f; // Ampiezza zig-zag
    [SerializeField] private float boltWidth = 0.35f; // Spessore fulmine
    [SerializeField] private Color boltColor = new Color(0.85f, 0.65f, 0.05f, 1f); // Colore giallo

    [Header("Effetto Visivo - Cerchio a Terra (2m)")]
    [SerializeField, Tooltip("LineRenderer che disegna il cerchio a terra intorno al nemico")] 
    private LineRenderer splashCircleRenderer; // Linea cerchio
    [SerializeField] private float circleDuration = 0.25f; // Durata cerchio
    [SerializeField] private float circleWidth = 0.1f; // Spessore cerchio
    [SerializeField] private int circleSegments = 36; // Lati cerchio
    [SerializeField, Tooltip("Leggero rialzo da terra per evitare compenetrazioni col pavimento")]
    private float groundOffset = 0.05f; // Rialzo terra

    private float boltTimeLeft; // Timer fulmine
    private float circleTimeLeft; // Timer cerchio
    private readonly HashSet<Health> hitTargets = new HashSet<Health>(); // Lista anti-doppioni

    protected override void Awake()
    {
        base.Awake(); // Awake padre

        if (boltRenderer != null) // Se assegnato
        {
            boltRenderer.enabled = false; // Nasconde fulmine
            boltRenderer.useWorldSpace = true; // Coordinate mondo
            boltRenderer.startWidth = boltWidth; // Larghezza inizio
            boltRenderer.endWidth = boltWidth * 0.7f; // Punta sottile
            boltRenderer.startColor = boltColor; // Colore inizio
            boltRenderer.endColor = boltColor; // Colore fine
        }

        if (splashCircleRenderer != null) // Se assegnato
        {
            splashCircleRenderer.enabled = false; // Nasconde cerchio
            splashCircleRenderer.loop = true; // Chiude anello
            splashCircleRenderer.useWorldSpace = true; // Coordinate mondo
            splashCircleRenderer.startWidth = circleWidth; // Larghezza inizio
            splashCircleRenderer.endWidth = circleWidth; // Larghezza fine
            splashCircleRenderer.startColor = boltColor; // Colore inizio
            splashCircleRenderer.endColor = boltColor; // Colore fine
        }
    }

    protected override void Update()
    {
        base.Update(); // Update padre

        if (boltRenderer != null && boltRenderer.enabled) // Fulmine acceso
        { // Inizio blocco
            boltTimeLeft -= Time.deltaTime; // Scala tempo
            if (boltTimeLeft <= 0f) // Tempo scaduto
            {
                boltRenderer.enabled = false; // Spegne fulmine
            }
        }

        if (splashCircleRenderer != null && splashCircleRenderer.enabled) // Cerchio acceso
        {
            circleTimeLeft -= Time.deltaTime; // Scala tempo
            if (circleTimeLeft <= 0f) // Tempo scaduto
            { 
                splashCircleRenderer.enabled = false; // Spegne cerchio
            }
        }
    } 

    protected override void Fire() // Esegue sparo
    { 
        Health primaryTarget = targeter.CurrentTarget; // Nemico vicino
        if (primaryTarget == null || primaryTarget.IsDead) return; // Controllo validità

        Vector3 impactCenter = primaryTarget.transform.position; // Posizione impatto

        // 1. Danno pieno al nemico più vicino
        primaryTarget.TakeDamage(damage); // Danno pieno

        // 2. Danno dimezzato ai nemici entro 2 metri dal nemico colpito
        ApplySplashDamage(impactCenter, primaryTarget); // Danno area

        // 3. Effetti visivi: fulmine dal cielo + cerchio giallo a terra di 2 metri
        DrawLightningFromSky(impactCenter); // Disegna fulmine
        DrawSplashCircle(impactCenter); // Disegna cerchio
    }

    private void ApplySplashDamage(Vector3 center, Health primaryTarget) // Colpisce vicini
    {
        hitTargets.Clear(); // Svuota lista
        hitTargets.Add(primaryTarget); // Esclude primario

        Collider[] hits = Physics.OverlapSphere(center, splashRadius, enemyMask, QueryTriggerInteraction.Collide); // Sfera 2m
        float splashDamage = damage * splashDamageMultiplier; // Calcola metà

        foreach (Collider hit in hits) // Scorre colpiti
        {
            Health health = hit.GetComponentInParent<Health>(); // Trova vita
            if (health == null || health.IsDead) continue; // Salta invalidi

            if (hitTargets.Add(health)) // Se nuovo
            { 
                health.TakeDamage(splashDamage); // Infligge danno
            }
        } 
    }

    private void DrawLightningFromSky(Vector3 impactPoint) // Saetta cielo
    {
        if (boltRenderer == null) return; // Controllo sicurezza

        // Calcola un punto in alto nel cielo sopra il nemico, leggermente inclinato a caso
        Vector2 randomXZ = Random.insideUnitCircle * skyHorizontalOffset; // Offset casuale
        Vector3 skyStartPoint = impactPoint + new Vector3(randomXZ.x, skyHeight, randomXZ.y); // Punto cielo

        int pointCount = Mathf.Max(2, boltSegments + 1); // Totale vertici
        boltRenderer.positionCount = pointCount; // Imposta vertici

        boltRenderer.SetPosition(0, skyStartPoint); // Vertice cielo
        boltRenderer.SetPosition(pointCount - 1, impactPoint); // Vertice nemico

        for (int i = 1; i < pointCount - 1; i++) // Vertici intermedi
        {
            float t = (float)i / (pointCount - 1); // Frazione percorso
            Vector3 point = Vector3.Lerp(skyStartPoint, impactPoint, t); // Punto linea
            point += Random.insideUnitSphere * jaggedness; // Spostamento casuale
            boltRenderer.SetPosition(i, point); // Assegna vertice
        }

        boltRenderer.enabled = true; // Mostra fulmine
        boltTimeLeft = boltDuration; // Avvia timer
    }

    private void DrawSplashCircle(Vector3 center) // Cerchio terra
    { 
        if (splashCircleRenderer == null) return; // Controllo sicurezza

        int segments = Mathf.Max(12, circleSegments); // Numero lati
        splashCircleRenderer.positionCount = segments; // Imposta vertici

        float angleStep = 360f / segments; // Gradi spicchio
        Vector3 groundCenter = new Vector3(center.x, center.y + groundOffset, center.z); // Centro rialzato

        for (int i = 0; i < segments; i++) // Giro completo
        { 
            float angleRad = Mathf.Deg2Rad * (i * angleStep); // Angolo radianti
            float x = Mathf.Cos(angleRad) * splashRadius; // Coordinata X
            float z = Mathf.Sin(angleRad) * splashRadius; // Coordinata Z

            splashCircleRenderer.SetPosition(i, groundCenter + new Vector3(x, 0f, z)); // Posiziona vertice
        } 

        splashCircleRenderer.enabled = true; // Mostra cerchio
        circleTimeLeft = circleDuration; // Avvia timer
    }

    private void OnDrawGizmosSelected() // Gizmo Editor
    {
        if (targeter != null && targeter.CurrentTarget != null) // Bersaglio presente
        { 
            Gizmos.color = new Color(0.85f, 0.65f, 0.05f, 0.6f); // Colore gizmo
            Gizmos.DrawWireSphere(targeter.CurrentTarget.transform.position, splashRadius); // Sfera debug
        } 
    } 
} 