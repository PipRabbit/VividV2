using System.Collections;
using UnityEngine;

public class StoryFlowController : MonoBehaviour
{
    public static StoryFlowController instance;

    [Tooltip("The game console. Optional: found automatically if left empty.")]
    public ConsoleInteractable console;

    private void Awake()
    {
        instance = this;
    }

    public void OnEnteredNewRoom()
    {
        StartCoroutine(PostRoomSequence());
    }

    private IEnumerator PostRoomSequence()
    {
        yield return new WaitForSeconds(0.8f);

        bool dialogueFinished = false;

        DialogueStarter.instance.PlayPostTransitionDialogue(() => dialogueFinished = true);

        yield return new WaitUntil(() => dialogueFinished);

        yield return new WaitForSeconds(0.2f);

        JournalSystem.instance.ShowLivingRoomEntry();

        JournalSystem.instance.TriggerScribbleEvent();

        HintSystem.Set(HintId.CheckJournalLivingRoom);
    }

    public void OnJournalClosedAfterScribble()
    {
        DialogueStarter.instance.PlayScribbleJournalDialogue(UnlockConsole);
    }

    private void UnlockConsole()
    {
        if (console == null)
            console = FindFirstObjectByType<ConsoleInteractable>();

        if (console != null)
            console.EnableInteraction();

        HintSystem.Set(HintId.PlayConsole);
    }

    // ---------- STAGE: AFTER THE MINIGAME ----------

    private bool minigameWonHandled = false;

    public void OnMinigameWon()
    {
        if (minigameWonHandled) return;
        minigameWonHandled = true;

        StartCoroutine(PostMinigameSequence());
    }

    private IEnumerator PostMinigameSequence()
    {
        yield return new WaitForSeconds(0.8f);

        bool dialogueFinished = false;

        DialogueStarter.instance.PlayMinigameWinDialogue(() => dialogueFinished = true);

        yield return new WaitUntil(() => dialogueFinished);

        yield return new WaitForSeconds(0.2f);

        OnPostMinigameDialogueFinished();
    }

    private void OnPostMinigameDialogueFinished()
    {
        GoToNursery();
    }

    // ---------- STAGE: THE NURSERY ----------

    private void GoToNursery()
    {
        RoomTransitionManager rooms = RoomTransitionManager.instance;
        rooms.BeginTransition(rooms.nurserySpawnPoint, OnEnteredNursery);
    }

    [ContextMenu("DEBUG: Go to nursery")]
    private void DebugGoToNursery()
    {
        if (BookSystem.instance != null)
            BookSystem.instance.ForceUnlock();

        GoToNursery();
    }

    private void OnEnteredNursery()
    {
        StartCoroutine(NurserySequence());
    }

    private IEnumerator NurserySequence()
    {
        yield return new WaitForSeconds(0.8f);

        bool done = false;
        DialogueStarter.instance.PlayNurseryArrivalDialogue(() => done = true);
        yield return new WaitUntil(() => done);

        yield return new WaitForSeconds(0.4f);

        done = false;
        DialogueStarter.instance.PlayNurseryCheckJournalDialogue(() => done = true);
        yield return new WaitUntil(() => done);

        JournalSystem.instance.ShowNurseryEntry();

        HintSystem.Set(HintId.CheckJournalNursery);

        bool journalClosed = false;
        JournalSystem.instance.onJournalClosed = () => journalClosed = true;
        yield return new WaitUntil(() => journalClosed);

        yield return new WaitForSeconds(0.5f);

        done = false;
        DialogueStarter.instance.PlayNurseryJournalReactionDialogue(() => done = true);
        yield return new WaitUntil(() => done);

        yield return new WaitForSeconds(0.3f);

        OnNurseryDiscoveryFinished();
    }

    private void OnNurseryDiscoveryFinished()
    {
        if (NurseryQuestManager.instance != null)
            NurseryQuestManager.instance.BeginQuest();
    }

    public void OnBloodCollected()
    {
        if (ComputerManager.instance != null)
            ComputerManager.instance.UnlockComputer();
    }

    public void OnResultsPrinted()
    {
        HintSystem.Clear();
        StartCoroutine(ResultsSequence());
    }

    private IEnumerator ResultsSequence()
    {
        yield return new WaitForSeconds(0.5f);

        bool done = false;
        DialogueStarter.instance.PlayResultsDialogue(() => done = true);
        yield return new WaitUntil(() => done);

        GoToKitchen();
    }

    // ---------- STAGE: THE KITCHEN ----------

    private void GoToKitchen()
    {
        RoomTransitionManager rooms = RoomTransitionManager.instance;
        rooms.BeginTransition(rooms.kitchenSpawnPoint, OnEnteredKitchen);
    }

    [ContextMenu("DEBUG: Go to kitchen")]
    private void DebugGoToKitchen()
    {
        if (BookSystem.instance != null)
            BookSystem.instance.ForceUnlock();

        GoToKitchen();
    }

    private void OnEnteredKitchen()
    {
        StartCoroutine(KitchenSequence());
    }

    private IEnumerator KitchenSequence()
    {
        yield return new WaitForSeconds(0.8f);

        bool done = false;
        DialogueStarter.instance.PlayKitchenArrivalDialogue(() => done = true);
        yield return new WaitUntil(() => done);

        yield return new WaitForSeconds(0.4f);

        done = false;
        DialogueStarter.instance.PlayKitchenChefDialogue(() => done = true);
        yield return new WaitUntil(() => done);

        yield return new WaitForSeconds(0.2f);

        OnKitchenIntroFinished();
    }

    private void OnKitchenIntroFinished()
    {
        if (KitchenQuestManager.instance != null)
            KitchenQuestManager.instance.BeginQuest();
    }

    public void OnKitchenPuzzleFinished()
    {
        HintSystem.Clear();

        RoomTransitionManager rooms = RoomTransitionManager.instance;

        if (rooms != null && rooms.tirednessManager != null)
            rooms.tirednessManager.StartBlackout();

        Debug.Log("Kitchen puzzle finished. Next stage goes here.");
    }
}