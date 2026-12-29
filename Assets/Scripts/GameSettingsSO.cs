using System;
using UnityEngine;

[CreateAssetMenu(fileName = "GameSettings", menuName = "VR Game/Game Settings")]
public class GameSettingsSO : ScriptableObject
{
    [Header("Animaux & Difficulté")]
    [Min(0)] public int animalCount = 5;
    [Range(0.5f, 3f)] public float hitDifficultyMultiplier = 1f;
    [Range(0.2f, 3f)] public float noiseSensitivity = 1f;
    public float baseNoiseRadius = 30f;

    [Header("Confort VR")]
    public bool enableDynamicVignette = true;

    [Header("Armes & Session")]
    public bool realisticMauserReload = true;
    public bool realisticWeaponReload = true;
    public bool timedHuntMode = false;
    public float huntDurationSeconds = 180f;
    [Min(50)] public int targetScore = 500;

    [Header("Score")]
    [SerializeField] private int score;
    public int Score => score;

    // Événements déclenchés uniquement quand une valeur change
    public event Action<int> OnScoreChanged;
    public event Action OnSettingsChanged;

    public void AddScore(int points)
    {
        score = Mathf.Max(0, score + points);
        OnScoreChanged?.Invoke(score);
    }

    public void ResetScore()
    {
        score = 0;
        OnScoreChanged?.Invoke(score);
    }

    public void NotifySettingsChanged()
    {
        OnSettingsChanged?.Invoke();
    }

    public float GetEffectiveNoiseRadius()
    {
        return baseNoiseRadius * noiseSensitivity;
    }

    private void OnValidate()
    {
        // Permet de voir les changements en direct dans l'Inspector pendant les tests
        OnScoreChanged?.Invoke(score);
        OnSettingsChanged?.Invoke();
    }
}