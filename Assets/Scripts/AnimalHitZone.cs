using UnityEngine;

public class AnimalHitZone : MonoBehaviour
{
    [Header("Zone critique")]
    public AnimalAI parentAnimal;
    public bool isCritical = true;
    public int damageMultiplier = 3;
    public int bonusPoints = 75;

    void Awake()
    {
        if (parentAnimal == null)
            parentAnimal = GetComponentInParent<AnimalAI>();
    }
}

