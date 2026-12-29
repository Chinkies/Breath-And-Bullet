using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

public class AnimalSpawnerManager : MonoBehaviour
{
    [Header("Données & Zones")]
    public GameSettingsSO gameSettings;
    public Transform[] zoneCenters;
    public float[] zoneRadii = new float[] { 26f, 24f, 22f };

    [Header("Prefabs d'animaux")]
    public GameObject cerfPrefab;
    public GameObject sanglierPrefab;
    public GameObject lievrePrefab;

    [Header("Références Scène")]
    public Transform animalsContainer;
    public Transform playerTransform;

    private readonly List<AnimalAI> spawnedAnimals = new List<AnimalAI>();
    private int huntedTotal;

    public int AliveCount
    {
        get
        {
            int count = 0;
            for (int i = 0; i < spawnedAnimals.Count; i++)
            {
                if (spawnedAnimals[i] != null && !spawnedAnimals[i].IsDead)
                    count++;
            }
            return count;
        }
    }

    public int DeadCount
    {
        get
        {
            int count = 0;
            for (int i = 0; i < spawnedAnimals.Count; i++)
            {
                if (spawnedAnimals[i] != null && spawnedAnimals[i].IsDead)
                    count++;
            }
            return count;
        }
    }

    public int HuntedTotal => huntedTotal;
    public event Action OnPopulationChanged;

    void OnEnable()
    {
        if (gameSettings != null)
            gameSettings.OnSettingsChanged += HandleSettingsChanged;

        if (spawnedAnimals.Count == 0)
            SpawnInitialHerd();
    }

    void OnDisable()
    {
        if (gameSettings != null)
            gameSettings.OnSettingsChanged -= HandleSettingsChanged;
    }

    private void HandleSettingsChanged()
    {
        SyncPopulationToSettings();
    }

    public void SpawnInitialHerd()
    {
        int targetCount = gameSettings != null ? Mathf.Max(1, gameSettings.animalCount) : 5;
        int zoneCount = (zoneCenters != null && zoneCenters.Length > 0) ? zoneCenters.Length : 1;

        for (int i = 0; i < targetCount; i++)
        {
            int zoneIdx = i % zoneCount;
            AnimalAI.AnimalSpecies sp = PickSpeciesForIndex(i);
            SpawnSpeciesInZone(zoneIdx, sp);
        }

        OnPopulationChanged?.Invoke();
    }

    private AnimalAI.AnimalSpecies PickSpeciesForIndex(int index)
    {
        int mod = index % 4;
        if (mod == 0 || mod == 2) return AnimalAI.AnimalSpecies.Cerf;
        if (mod == 1) return AnimalAI.AnimalSpecies.Sanglier;
        return AnimalAI.AnimalSpecies.Lievre;
    }

    public AnimalAI SpawnSpeciesInZone(int zoneIndex, AnimalAI.AnimalSpecies species)
    {
        GameObject prefab = GetPrefabForSpecies(species);
        if (prefab == null) return null;

        int resolvedZone = ResolveZoneIndex(zoneIndex);
        Vector3 center = (zoneCenters != null && resolvedZone >= 0 && resolvedZone < zoneCenters.Length && zoneCenters[resolvedZone] != null)
            ? zoneCenters[resolvedZone].position
            : transform.position;
        float radius = (zoneRadii != null && resolvedZone >= 0 && resolvedZone < zoneRadii.Length)
            ? zoneRadii[resolvedZone]
            : 22f;

        Vector3 spawnPos = SamplePointInZone(center, radius);
        Quaternion spawnRot = Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f);
        Transform parent = animalsContainer != null ? animalsContainer : transform;

        GameObject go = Instantiate(prefab, spawnPos, spawnRot, parent);
        AnimalAI ai = go.GetComponent<AnimalAI>();
        if (ai != null)
        {
            ai.Configure(center, radius, gameSettings);
            ai.OnDied += HandleAnimalDied;
            spawnedAnimals.Add(ai);
        }

        OnPopulationChanged?.Invoke();
        return ai;
    }

    public void SyncPopulationToSettings()
    {
        if (gameSettings == null) return;

        CleanupNullEntries();
        int desiredAlive = Mathf.Max(0, gameSettings.animalCount);
        int currentAlive = AliveCount;
        int zoneCount = (zoneCenters != null && zoneCenters.Length > 0) ? zoneCenters.Length : 1;

        while (currentAlive < desiredAlive)
        {
            int idx = spawnedAnimals.Count;
            SpawnSpeciesInZone(idx % zoneCount, PickSpeciesForIndex(idx));
            currentAlive++;
        }

        for (int i = spawnedAnimals.Count - 1; i >= 0 && currentAlive > desiredAlive; i--)
        {
            if (spawnedAnimals[i] != null && !spawnedAnimals[i].IsDead)
            {
                spawnedAnimals[i].OnDied -= HandleAnimalDied;
                Destroy(spawnedAnimals[i].gameObject);
                spawnedAnimals.RemoveAt(i);
                currentAlive--;
            }
        }

        OnPopulationChanged?.Invoke();
    }

    public void RespawnAllAnimals()
    {
        for (int i = spawnedAnimals.Count - 1; i >= 0; i--)
        {
            if (spawnedAnimals[i] != null)
            {
                spawnedAnimals[i].OnDied -= HandleAnimalDied;
                Destroy(spawnedAnimals[i].gameObject);
            }
        }
        spawnedAnimals.Clear();
        SpawnInitialHerd();
    }

    public void ClearDeadAnimals()
    {
        for (int i = spawnedAnimals.Count - 1; i >= 0; i--)
        {
            if (spawnedAnimals[i] == null || spawnedAnimals[i].IsDead)
            {
                if (spawnedAnimals[i] != null)
                {
                    spawnedAnimals[i].OnDied -= HandleAnimalDied;
                    Destroy(spawnedAnimals[i].gameObject);
                }
                spawnedAnimals.RemoveAt(i);
            }
        }
        OnPopulationChanged?.Invoke();
    }

    private void HandleAnimalDied(AnimalAI animal)
    {
        huntedTotal++;
        OnPopulationChanged?.Invoke();
    }

    private void CleanupNullEntries()
    {
        for (int i = spawnedAnimals.Count - 1; i >= 0; i--)
        {
            if (spawnedAnimals[i] == null)
                spawnedAnimals.RemoveAt(i);
        }
    }

    private GameObject GetPrefabForSpecies(AnimalAI.AnimalSpecies species)
    {
        switch (species)
        {
            case AnimalAI.AnimalSpecies.Sanglier:
                return sanglierPrefab != null ? sanglierPrefab : cerfPrefab;
            case AnimalAI.AnimalSpecies.Lievre:
                return lievrePrefab != null ? lievrePrefab : cerfPrefab;
            default:
                return cerfPrefab;
        }
    }

    private int ResolveZoneIndex(int requestedIndex)
    {
        if (zoneCenters == null || zoneCenters.Length == 0) return -1;
        if (requestedIndex >= 0 && requestedIndex < zoneCenters.Length) return requestedIndex;

        if (playerTransform != null)
        {
            int bestIdx = 0;
            float bestDist = float.MaxValue;
            for (int i = 0; i < zoneCenters.Length; i++)
            {
                if (zoneCenters[i] == null) continue;
                float d = Vector3.SqrMagnitude(zoneCenters[i].position - playerTransform.position);
                if (d < bestDist)
                {
                    bestDist = d;
                    bestIdx = i;
                }
            }
            return bestIdx;
        }

        return UnityEngine.Random.Range(0, zoneCenters.Length);
    }

    private Vector3 SamplePointInZone(Vector3 center, float radius)
    {
        int walkableArea = NavMesh.GetAreaFromName("Walkable");
        int areaMask = walkableArea >= 0 ? (1 << walkableArea) : NavMesh.AllAreas;

        for (int attempt = 0; attempt < 8; attempt++)
        {
            Vector2 rnd = UnityEngine.Random.insideUnitCircle * (radius * 0.75f);
            Vector3 candidate = center + new Vector3(rnd.x, 0f, rnd.y);
            if (NavMesh.SamplePosition(candidate, out NavMeshHit hit, 8f, areaMask))
                return hit.position;
        }

        if (NavMesh.SamplePosition(center, out NavMeshHit centerHit, 12f, areaMask))
            return centerHit.position;

        return center;
    }
}

