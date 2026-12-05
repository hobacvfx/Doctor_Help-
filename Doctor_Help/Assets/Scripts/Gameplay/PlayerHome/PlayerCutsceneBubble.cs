using UnityEngine;
using UnityEngine.Rendering;

namespace DoctorHelp
{
    // The player's speech bubble during a walking-scene cutscene (day 1 intro, day 4 dart booth).
    // The bubble sits under the art (All), which flips with the facing, and the walking avatar root itself is turned
    // 180 degrees around Y (mirroring any child). While mounted, the bubble hangs on a temporary child of the root that
    // is unrotated in the world, keeping its authored local pose: readable text, tail towards the player. Its own
    // sorting group at the root keeps counters and characters from hiding it. Restore puts everything back.
    internal sealed class PlayerCutsceneBubble
    {
        private Transform bubble, parent, mount;
        private Vector3 position, scale;
        private Quaternion rotation;
        private SortingGroup sorting;
        private bool addedSorting, sortingWasAtRoot;
        private int sortingOrderBefore;
        private NpcDialogue speaker;
        private bool anchoredBefore;

        // shift: moves the bubble right, in the avatar's units, so its tail sits over the head and the text has room.
        internal void Mount(Transform player, string name, float shift, int sortingOrder, bool anchorToHead = false)
        {
            Restore();
            bubble = player != null ? player.Find("All/ChatBox") : null;
            if (bubble == null) return;
            speaker = player.GetComponent<NpcDialogue>();
            if (speaker != null) { anchoredBefore = speaker.AnchorScriptedTailToHead; speaker.AnchorScriptedTailToHead = anchorToHead; }
            parent = bubble.parent;
            position = bubble.localPosition;
            rotation = bubble.localRotation;
            scale = bubble.localScale;
            mount = new GameObject(name).transform;
            mount.SetParent(player, false);
            mount.rotation = Quaternion.identity;
            mount.position = player.position + Vector3.right * (anchorToHead ? 0 : shift * Mathf.Abs(player.lossyScale.x));
            bubble.SetParent(mount, false);
            if (!bubble.TryGetComponent(out sorting))
            {
                sorting = bubble.gameObject.AddComponent<SortingGroup>();
                addedSorting = true;
            }
            sortingWasAtRoot = sorting.sortAtRoot;
            sortingOrderBefore = sorting.sortingOrder;
            sorting.sortAtRoot = true;
            sorting.sortingOrder = sortingOrder;
        }

        internal void Restore()
        {
            speaker?.CancelSpeech();
            if (speaker != null) speaker.AnchorScriptedTailToHead = anchoredBefore;
            if (bubble != null && parent != null)
            {
                bubble.SetParent(parent, false);
                bubble.localPosition = position;
                bubble.localRotation = rotation;
                bubble.localScale = scale;
            }
            if (mount != null) Object.Destroy(mount.gameObject);
            if (sorting != null)
            {
                if (addedSorting) Object.Destroy(sorting);
                else { sorting.sortAtRoot = sortingWasAtRoot; sorting.sortingOrder = sortingOrderBefore; }
            }
            bubble = parent = mount = null;
            sorting = null;
            addedSorting = false;
            speaker = null;
        }
    }
}
