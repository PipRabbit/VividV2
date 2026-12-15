using UnityEngine;

public class FryerInteractable : MonoBehaviour, IWorldInteractable
{
    public bool IsAvailable =>
        KitchenQuestManager.instance != null && KitchenQuestManager.instance.CanUseFryer;

    public void Activate()
    {
        if (KitchenQuestManager.instance != null)
            KitchenQuestManager.instance.OnFryerUsed();
    }
}
