using System;
using System.Collections;
using UnityEngine;

public class KitchenQuestManager : MonoBehaviour
{
    public static KitchenQuestManager instance;

    public GameObject chickenObject;
    public GameObject oliveOilObject;
    public GameObject honeyObject;
    public GameObject lemonObject;

    public GameObject cookingEffect;
    public float cookTime = 4f;
    public float resultsThoughtDelay = 6f;

    enum Stage
    {
        NotStarted,
        TalkToChef,
        ResultsDelay,
        ReadResults,
        GatherBasics,
        Fry1,
        Serve1,
        FindExtras,
        Fry2,
        Serve2,
        Done
    }

    Stage stage = Stage.NotStarted;

    bool cooking;
    Coroutine thoughtRoutine;

    public bool IsCooking => cooking;
    public bool LocksPlayer => cooking || stage == Stage.Done;

    public bool CanTalkToChef =>
        stage != Stage.NotStarted && stage != Stage.Done && !cooking;

    public bool CanUseFryer =>
        (stage == Stage.Fry1 || stage == Stage.Fry2) && !cooking;

    void Awake()
    {
        instance = this;
    }

    void Start()
    {
        SetPickup(chickenObject, false);
        SetPickup(oliveOilObject, false);
        SetPickup(honeyObject, false);
        SetPickup(lemonObject, false);

        if (cookingEffect != null)
            cookingEffect.SetActive(false);

        if (HotbarInventory.instance != null)
            HotbarInventory.instance.onItemAdded += HandleItemAdded;
    }

    void OnDestroy()
    {
        if (HotbarInventory.instance != null)
            HotbarInventory.instance.onItemAdded -= HandleItemAdded;
    }

    void SetPickup(GameObject obj, bool pickable)
    {
        if (obj == null) return;

        obj.SetActive(true);

        ItemPickup pickup = obj.GetComponentInChildren<ItemPickup>(true);
        if (pickup != null)
            pickup.pickupEnabled = pickable;
    }

    bool Has(ItemType item)
    {
        return HotbarInventory.instance != null && HotbarInventory.instance.HasItem(item);
    }

    [ContextMenu("DEBUG: Give results and flashlight")]
    void DebugGiveStartingItems()
    {
        HotbarInventory.instance.AddItemSilently(ItemType.PrintedResults);
        HotbarInventory.instance.AddItemSilently(ItemType.Flashlight);
    }

    public void BeginQuest()
    {
        if (stage != Stage.NotStarted) return;

        stage = Stage.TalkToChef;
        HintSystem.Set(HintId.TalkToChef);
    }

    public void OnChefTalk()
    {
        if (!CanTalkToChef) return;

        DialogueStarter d = DialogueStarter.instance;

        switch (stage)
        {
            case Stage.TalkToChef:
                HintSystem.Clear();
                d.PlayChefFirstTalkDialogue(AfterFirstTalk);
                break;

            case Stage.Serve1:
                if (Has(ItemType.CookedChicken))
                    d.PlayChefTasteFirstDialogue(AfterFirstTaste);
                else
                    d.PlayChefNudgeDialogue();
                break;

            case Stage.Serve2:
                if (Has(ItemType.GlazedChicken))
                {
                    HintSystem.Clear();
                    d.PlayChefTasteFinalDialogue(AfterFinalTaste);
                }
                else
                    d.PlayChefNudgeDialogue();
                break;

            case Stage.FindExtras:
            case Stage.Fry2:
                d.PlayChefNeedsMoreDialogue();
                break;

            default:
                d.PlayChefNudgeDialogue();
                break;
        }
    }

    void AfterFirstTalk()
    {
        stage = Stage.ResultsDelay;
        thoughtRoutine = StartCoroutine(ResultsThoughtRoutine());
    }

    IEnumerator ResultsThoughtRoutine()
    {
        yield return new WaitForSeconds(resultsThoughtDelay);

        yield return new WaitUntil(() =>
            DialogueSystem.instance == null || !DialogueSystem.instance.IsOpen);

        thoughtRoutine = null;
        stage = Stage.ReadResults;

        HintSystem.Set(HintId.ReadResults);
        DialogueStarter.instance.PlayResultsThoughtDialogue();
    }

    public void OnResultsUsed()
    {
        if (stage != Stage.ResultsDelay && stage != Stage.ReadResults) return;

        if (thoughtRoutine != null)
        {
            StopCoroutine(thoughtRoutine);
            thoughtRoutine = null;
        }

        stage = Stage.GatherBasics;
        HintSystem.Clear();

        DialogueStarter.instance.PlayChefConfiscateDialogue(AfterConfiscation);
    }

    void AfterConfiscation()
    {
        HotbarInventory.instance.RemoveItem(ItemType.PrintedResults);
        HotbarInventory.instance.RemoveItem(ItemType.Flashlight);

        SetPickup(chickenObject, true);
        SetPickup(oliveOilObject, true);

        HintSystem.Set(HintId.FindBasics);

        CheckBasics();
    }

    void HandleItemAdded(ItemType item)
    {
        if (stage == Stage.GatherBasics && (item == ItemType.Chicken || item == ItemType.OliveOil))
            CheckBasics();

        if (stage == Stage.FindExtras && (item == ItemType.Honey || item == ItemType.Lemon))
            CheckExtras();
    }

    void CheckBasics()
    {
        if (stage != Stage.GatherBasics) return;
        if (!Has(ItemType.Chicken) || !Has(ItemType.OliveOil)) return;

        stage = Stage.Fry1;
        HintSystem.Set(HintId.UseFryer1);
        DialogueStarter.instance.PlayBasicsThoughtDialogue();
    }

    void CheckExtras()
    {
        if (stage != Stage.FindExtras) return;
        if (!Has(ItemType.Honey) || !Has(ItemType.Lemon) || !Has(ItemType.CookedChicken)) return;

        stage = Stage.Fry2;
        HintSystem.Set(HintId.UseFryer2);
        DialogueStarter.instance.PlayExtrasThoughtDialogue();
    }

    public void OnFryerUsed()
    {
        if (!CanUseFryer) return;

        if (stage == Stage.Fry1)
        {
            if (!Has(ItemType.Chicken) || !Has(ItemType.OliveOil))
            {
                DialogueStarter.instance.PlayFryMissingDialogue();
                return;
            }

            StartCoroutine(Cook(
                new[] { ItemType.Chicken, ItemType.OliveOil },
                ItemType.CookedChicken,
                AfterFry1));
        }
        else
        {
            if (!Has(ItemType.CookedChicken) || !Has(ItemType.Honey) || !Has(ItemType.Lemon))
            {
                DialogueStarter.instance.PlayFryMissingDialogue();
                return;
            }

            StartCoroutine(Cook(
                new[] { ItemType.CookedChicken, ItemType.Honey, ItemType.Lemon },
                ItemType.GlazedChicken,
                AfterFry2));
        }
    }

    IEnumerator Cook(ItemType[] inputs, ItemType output, Action onDone)
    {
        cooking = true;
        HintSystem.Clear();

        foreach (ItemType input in inputs)
            HotbarInventory.instance.RemoveItem(input);

        if (cookingEffect != null)
            cookingEffect.SetActive(true);

        yield return new WaitForSeconds(cookTime);

        if (cookingEffect != null)
            cookingEffect.SetActive(false);

        HotbarInventory.instance.AddItem(output);

        cooking = false;
        onDone?.Invoke();
    }

    void AfterFry1()
    {
        stage = Stage.Serve1;
        HintSystem.Set(HintId.ServeChef1);
        DialogueStarter.instance.PlayFryDone1Dialogue();
    }

    void AfterFry2()
    {
        stage = Stage.Serve2;
        HintSystem.Set(HintId.ServeChef2);
        DialogueStarter.instance.PlayFryDone2Dialogue();
    }

    void AfterFirstTaste()
    {
        stage = Stage.FindExtras;

        SetPickup(honeyObject, true);
        SetPickup(lemonObject, true);

        HintSystem.Set(HintId.FindHoneyLemon);

        CheckExtras();
    }

    void AfterFinalTaste()
    {
        stage = Stage.Done;
        HintSystem.Clear();

        if (StoryFlowController.instance != null)
            StoryFlowController.instance.OnKitchenPuzzleFinished();
    }
}
