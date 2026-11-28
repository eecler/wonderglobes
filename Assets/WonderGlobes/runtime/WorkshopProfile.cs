using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace WonderGlobes
{
    internal enum WorkshopDay { Ready, Working, Closed }

    [Serializable]
    internal sealed class WorkshopProfile
    {
        private string saveLocation;
        private const string workshopKey = "WonderGlobes.Workshop.1";
#if UNITY_EDITOR
        internal static string SaveKey { get; set; } = workshopKey;
#else
        private static string SaveKey => workshopKey;
#endif
        internal const int orderPay = 24;
        internal const float dayDuration = 9f * 60f;
        private const int openingMinute = 9 * 60;
        private const int closingMinute = 22 * 60;
        internal static WorkshopProfile Active { get; private set; }

        [Serializable]
        internal sealed class Receipt
        {
            public int day;
            public int order;
            public string title;
            public string visitor;
            public string message;
            public int rating;
            public int amount;
            public string decoration;
        }

        [Serializable]
        internal sealed class MountedPart
        {
            public string id;
            public Vector3 position;
            public Quaternion rotation;
        }

        [Serializable]
        internal sealed class Checkpoint
        {
            public int order;
            public bool greeted;
            public bool revised;
            public bool ended;
            public bool closed;
            public Dialogue dialogue;
            public float filling;
            public MountedPart[] contents;
        }

        public int version = 2;
        public int day = 1;
        public WorkshopDay dayState;
        public float elapsedSeconds;
        public Checkpoint checkpoint = new();
        public List<Receipt> ledger = new();

        internal event Action Changed;
        internal int Balance
        {
            get
            {
                int balance = 0;
                foreach (var receipt in ledger) balance += receipt.amount;
                return balance;
            }
        }

        internal int Completed => ledger.Count(receipt => receipt.rating > 0);
        internal IEnumerable<Receipt> Today => ledger.Where(receipt => receipt.day == day);
        internal int OrdersToday => Today.Count(receipt => receipt.rating > 0);
        internal bool Owns(string id) => ledger.Exists(receipt => receipt.decoration == id);

        internal int GameMinute => openingMinute +
            Mathf.FloorToInt((closingMinute - openingMinute) * Mathf.Clamp01(elapsedSeconds / dayDuration));
        internal string Clock => $"{GameMinute / 60:00}:{GameMinute % 60:00}";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetSession() => Active = null;

#if UNITY_EDITOR
        internal static void ReleaseTestProfile() => Active = null;
#endif

        internal static bool HasSave => Read() != null;

        internal static bool Open(bool fresh)
        {
            Active = fresh ? new WorkshopProfile() : Read();
            if (Active == null) return false;
            Active.saveLocation = SaveKey;
            Active.Save();
            return true;
        }

        private static WorkshopProfile Read() => Deserialize(PlayerPrefs.GetString(SaveKey));

        internal static WorkshopProfile Deserialize(string json)
        {
            if (string.IsNullOrEmpty(json)) return null;
            try
            {
                var profile = JsonUtility.FromJson<WorkshopProfile>(json);
                if (profile == null || profile.version is < 1 or > 2 || profile.day <= 0 ||
                    profile.checkpoint == null || profile.ledger == null ||
                    profile.ledger.Exists(receipt => receipt == null)) return null;
                if (profile.version == 1)
                {
                    profile.dayState = profile.checkpoint.ended ? WorkshopDay.Closed : WorkshopDay.Working;
                    if (profile.checkpoint.ended) profile.elapsedSeconds = dayDuration;
                    profile.version = 2;
                }
                return profile;
            }
            catch (ArgumentException)
            {
                return null;
            }
        }

        internal void Save()
        {
            if (Active == this && saveLocation != null)
            {
                PlayerPrefs.SetString(saveLocation, JsonUtility.ToJson(this));
                PlayerPrefs.Save();
            }
            Changed?.Invoke();
        }

        internal void Complete(int order, Wish wish, string feedback)
        {
            if (ledger.Exists(receipt => receipt.day == day && receipt.order == order && receipt.rating > 0))
                return;
            ledger.Add(new Receipt
            {
                day = day, order = order, title = wish.title, visitor = wish.visitor,
                message = feedback, rating = 5, amount = orderPay
            });
        }

        internal bool Buy(WorkshopDecoration item)
        {
            if (item == null || item.price <= 0 || string.IsNullOrEmpty(item.id) || Owns(item.id) || Balance < item.price)
                return false;
            ledger.Add(new Receipt { day = day, title = item.title, decoration = item.id, amount = -item.price });
            Save();
            return true;
        }
    }

    [Serializable]
    public sealed class WorkshopDecoration
    {
        public string id;
        public string title;
        public string category;
        public string icon;
        public int price;
        public GameObject placement;
    }
}
