using UnityEngine;

public class ChefInteractable : MonoBehaviour, IWorldInteractable
{
    public bool IsAvailable =>
        KitchenQuestManager.instance != null && KitchenQuestManager.instance.CanTalkToChef;

    public void Activate()
    {
        if (KitchenQuestManager.instance != null)
            KitchenQuestManager.instance.OnChefTalk();
    }
}
