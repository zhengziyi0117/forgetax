using UnityEngine;
using ForgeTax.Multiplayer;

namespace ForgeTax.Workshop
{
    public enum InteractableKind
    {
        StarterRelic = 0,
        Anvil = 1,
        Furnace = 2,
        DragonAltar = 3,
        TributeBell = 4,
        SwordRack = 5,
        VendingInsert = 6,
        VendingSlot = 7,
        GhostMerchant = 8,
        FloorSword = 9,
        EquippedRelicSlot = 10,
        GhostOffer = 12,
        VendingReroll = 13,
        WorkshopDoor = 14
    }

    /// <summary>
    /// Attached to 3D colliders across both the local workshop and connected teammates' 3D workshops
    /// so direct 3D taps and the center-screen crosshair resolve cleanly to world interactions.
    /// </summary>
    public sealed class WorkshopInteractable : MonoBehaviour
    {
        public InteractableKind kind;
        public int slotIndex;
        public int swordId = -1;
        public string relicId;
        public string displayName;
        public string actionHint;

        /// <summary>Empty/null for the local player's own workshop; set to teammate's playerId inside a RemoteWorkshopInstance or on a door.</summary>
        public string ownerPlayerId;
        public RemoteWorkshopInstance remoteWorkshop;
        public WorkshopDoorController doorController;

        public bool IsRemoteOwned => remoteWorkshop != null;
    }
}
