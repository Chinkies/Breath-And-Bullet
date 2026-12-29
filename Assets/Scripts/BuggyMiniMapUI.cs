using TMPro;
using UnityEngine;

public class BuggyMiniMapUI : MonoBehaviour
{
    [Header("Références Carte")]
    public Transform buggyTransform;
    public RectTransform mapArea;
    public RectTransform playerArrow;
    public TMP_Text nearestZoneText;

    [Header("Zones & Cadrage Monde")]
    public Transform[] zoneTargets;
    public string[] zoneNames = new string[] { "Zone 1", "Zone 2", "Zone 3" };
    public Vector2 worldCenter = new Vector2(0f, 90f);
    public Vector2 worldSize = new Vector2(220f, 220f);

    void Update()
    {
        if (buggyTransform == null || mapArea == null) return;

        if (playerArrow != null)
        {
            float nx = (buggyTransform.position.x - worldCenter.x) / Mathf.Max(1f, worldSize.x);
            float nz = (buggyTransform.position.z - worldCenter.y) / Mathf.Max(1f, worldSize.y);
            float px = Mathf.Clamp(nx, -0.46f, 0.46f) * mapArea.rect.width;
            float py = Mathf.Clamp(nz, -0.46f, 0.46f) * mapArea.rect.height;

            playerArrow.anchoredPosition = new Vector2(px, py);
            playerArrow.localRotation = Quaternion.Euler(0f, 0f, -buggyTransform.eulerAngles.y);
        }

        if (nearestZoneText != null && zoneTargets != null && zoneTargets.Length > 0)
        {
            float bestDist = float.MaxValue;
            int bestIdx = -1;
            for (int i = 0; i < zoneTargets.Length; i++)
            {
                if (zoneTargets[i] == null) continue;
                float d = Vector3.Distance(buggyTransform.position, zoneTargets[i].position);
                if (d < bestDist)
                {
                    bestDist = d;
                    bestIdx = i;
                }
            }

            if (bestIdx >= 0)
            {
                string label = (zoneNames != null && bestIdx < zoneNames.Length) ? zoneNames[bestIdx] : ("Zone " + (bestIdx + 1));
                nearestZoneText.text = $"{label} : {Mathf.RoundToInt(bestDist)}m";
            }
        }
    }
}

