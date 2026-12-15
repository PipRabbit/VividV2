using UnityEngine;

public class ItemPickup : MonoBehaviour
{
    public ItemType itemType;
    public string[] pickupLines;
    public bool pickupEnabled = true;
    public bool hideSprite = false;

    void Awake()
    {
        if (!hideSprite) return;

        foreach (SpriteRenderer sprite in GetComponentsInChildren<SpriteRenderer>(true))
            sprite.enabled = false;
    }
}
