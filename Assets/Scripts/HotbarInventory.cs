using UnityEngine;
using UnityEngine.UI;

public class HotbarInventory : MonoBehaviour
{
    public static HotbarInventory instance;

    public Image[] slotIcons;

    public Sprite bookSprite;
    public Sprite waterSprite;
    public Sprite flashlightSprite;
    public Sprite pillSprite;
    public Sprite checklistSprite;
    public Sprite syringeSprite;
    public Sprite testTubeSprite;
    public Sprite syringeBloodSprite;
    public Sprite printedResultsSprite;
    public Sprite chickenSprite;
    public Sprite oliveOilSprite;
    public Sprite honeySprite;
    public Sprite lemonSprite;
    public Sprite cookedChickenSprite;
    public Sprite glazedChickenSprite;

    [Tooltip("Optional. If left empty it is found automatically at runtime.")]
    public FlashlightSpawner flashlightSpawner;

    public System.Action<ItemType> onItemAdded;
    public System.Action<ItemType> onItemUsed;

    private bool hasBook = false;
    private bool hasWater = false;

    private bool triggeredFlashlightDialogue = false;
    private bool triggeredFinalDialogue = false;

    private bool waterUnlocked = false;   // water can only be used once the pill-pickup dialogue has played

    private bool pillConsumed = false;
    private bool waterConsumed = false;
    private bool dizzinessTriggered = false;

    void Awake()
    {
        instance = this;
    }

    void Start()
    {
        for (int i = 0; i < slotIcons.Length; i++)
        {
            slotIcons[i].sprite = null;
            slotIcons[i].color = new Color(1, 1, 1, 0);
        }
    }

    /// <summary>Returns false (and changes nothing) if the item could not be added, e.g. hotbar full.</summary>
    public bool AddItem(ItemType item)
    {
        Sprite spriteToUse = GetSprite(item);
        if (spriteToUse == null) return false;

        int freeSlot = FindFreeSlot();
        if (freeSlot < 0)
        {
            Debug.Log("Hotbar is full, could not pick up: " + item);
            return false;
        }

        slotIcons[freeSlot].sprite = spriteToUse;
        slotIcons[freeSlot].color = Color.white;

        if (item == ItemType.Book) hasBook = true;
        if (item == ItemType.Water) hasWater = true;

        // FLASHLIGHT TRIGGER
        if (hasBook && hasWater && !triggeredFlashlightDialogue)
        {
            triggeredFlashlightDialogue = true;

            if (flashlightSpawner == null)
                flashlightSpawner = FindFirstObjectByType<FlashlightSpawner>();

            DialogueSystem.instance.StartDialogue(new string[]
            {
                "Where could I have misplaced my flashlight?"
            }, SpawnFlashlight);
        }

        if (item == ItemType.Flashlight && !triggeredFinalDialogue)
        {
            triggeredFinalDialogue = true;
            DialogueStarter.instance.PlayFlashlightDialogue();
            HintSystem.Set(HintId.ReadBook);
        }

        if (item == ItemType.Pill_1)
        {
            waterUnlocked = true;
            DialogueStarter.instance.PlayPillPickupDialogue();
            HintSystem.Set(HintId.TakeMedication);
        }

        onItemAdded?.Invoke(item);

        return true;
    }

    int FindFreeSlot()
    {
        for (int i = 0; i < slotIcons.Length; i++)
        {
            if (slotIcons[i].sprite == null)
                return i;
        }
        return -1;
    }

    public bool AddItemSilently(ItemType item)
    {
        Sprite sprite = GetSprite(item);
        if (sprite == null) return false;

        int freeSlot = FindFreeSlot();
        if (freeSlot < 0) return false;

        slotIcons[freeSlot].sprite = sprite;
        slotIcons[freeSlot].color = Color.white;
        return true;
    }

    public bool HasFreeSlot()
    {
        return FindFreeSlot() >= 0;
    }

    void SpawnFlashlight()
    {
        if (flashlightSpawner != null)
            flashlightSpawner.SpawnFlashlight();

        HintSystem.Set(HintId.FindFlashlight);
    }

    public void UseSlot(int index)
    {
        if (index < 0 || index >= slotIcons.Length) return;

        Sprite sprite = slotIcons[index].sprite;
        if (sprite == null) return;

        // Don't let items be used while a dialogue is on screen (would overwrite it).
        if (DialogueSystem.instance != null && DialogueSystem.instance.IsOpen) return;

        if (RoomTransitionManager.instance != null && RoomTransitionManager.instance.IsTransitioning) return;

        if (ComputerManager.instance != null && ComputerManager.instance.IsOpen) return;

        if (KitchenQuestManager.instance != null && KitchenQuestManager.instance.LocksPlayer) return;

        if (sprite == bookSprite)
        {
            if (BookSystem.instance != null)
                BookSystem.instance.UseBookFromHotbar();
        }
        else if (sprite == pillSprite)
        {
            ConsumePill(index);
        }
        else if (sprite == waterSprite)
        {
            if (!waterUnlocked) return;

            ConsumeWater(index);
        }
        else if (sprite == checklistSprite)
        {
            ConsumeChecklist(index);
        }
        else if (sprite == printedResultsSprite)
        {
            if (KitchenQuestManager.instance != null)
                KitchenQuestManager.instance.OnResultsUsed();
        }
    }

    void ConsumePill(int index)
    {
        ClearSlot(index);
        pillConsumed = true;
        CheckDizzinessTrigger();
    }

    void ConsumeWater(int index)
    {
        ClearSlot(index);
        waterConsumed = true;
        CheckDizzinessTrigger();
    }

    void ConsumeChecklist(int index)
    {
        ClearSlot(index);
        onItemUsed?.Invoke(ItemType.Checklist);
    }

    void ClearSlot(int index)
    {
        slotIcons[index].sprite = null;
        slotIcons[index].color = new Color(1, 1, 1, 0);
    }

    void CheckDizzinessTrigger()
    {
        if (dizzinessTriggered) return;

        if (pillConsumed && waterConsumed)
        {
            dizzinessTriggered = true;
            HintSystem.Clear();
            DialogueStarter.instance.PlayDizzinessDialogue(StartBlackoutTransition);
        }
    }

    void StartBlackoutTransition()
    {
        RoomTransitionManager.instance.BeginTransition();
    }

    Sprite GetSprite(ItemType item)
    {
        switch (item)
        {
            case ItemType.Book: return bookSprite;
            case ItemType.Water: return waterSprite;
            case ItemType.Flashlight: return flashlightSprite;
            case ItemType.Pill_1: return pillSprite;
            case ItemType.Checklist: return checklistSprite;
            case ItemType.Syringe: return syringeSprite;
            case ItemType.TestTube: return testTubeSprite;
            case ItemType.SyringeWithBlood: return syringeBloodSprite;
            case ItemType.PrintedResults: return printedResultsSprite;
            case ItemType.Chicken: return chickenSprite;
            case ItemType.OliveOil: return oliveOilSprite;
            case ItemType.Honey: return honeySprite;
            case ItemType.Lemon: return lemonSprite;
            case ItemType.CookedChicken: return cookedChickenSprite;
            case ItemType.GlazedChicken: return glazedChickenSprite;
        }
        return null;
    }

    public bool HasItem(ItemType item)
    {
        Sprite s = GetSprite(item);
        if (s == null) return false;

        for (int i = 0; i < slotIcons.Length; i++)
            if (slotIcons[i].sprite == s) return true;

        return false;
    }

    public bool RemoveItem(ItemType item)
    {
        Sprite s = GetSprite(item);
        if (s == null) return false;

        for (int i = 0; i < slotIcons.Length; i++)
        {
            if (slotIcons[i].sprite == s)
            {
                ClearSlot(i);
                return true;
            }
        }
        return false;
    }
}
