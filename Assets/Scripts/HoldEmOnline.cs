using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using Unity.Networking.Transport;
using UnityEngine;
using UnityEngine.UI;

namespace HoldEm
{
    /// <summary>
    /// Playing with others. The host runs the game and the computer players; a guest takes over one of
    /// the computer's seats at the next hand, and is only ever sent the cards they are allowed to see.
    /// </summary>
    public sealed partial class HoldEmGame
    {
        private const int Seats = 6;
        private const float SecondsToAct = 45f;
        private static readonly string[] Names = { "You", "Ada", "Boris", "Cleo", "Dmitri", "Edna" };

        [Serializable]
        private sealed class Message
        {
            public string type, name, text;
            public int action, raiseTo, turn, hand, seat;
            public bool seated;
            public Snapshot view;
        }

        private sealed class Guest
        {
            public string Name;
            public int Seat;
            /// <summary>False until the next hand, while the computer finishes the current one.</summary>
            public bool Seated;
        }

        private Link link;
        private readonly Dictionary<int, Guest> guests = new Dictionary<int, Guest>();
        private bool hosting, joined, seated, connecting;
        private string myName = "";
        private int turnNumber, handNumber;
        private float waited;

        private Lan.Beacon beacon;
        private InputField address;
        private string where = ""; // this table's address, while hosting
        private bool answered;     // the host has sent the table
        private Text room;
        private string notice = ""; // why the last online game ended
        private Button online, hostOwn;

        private bool Guesting => joined;

        // ---- hosting ----

        public void StartHosting(Link connection, string name)
        {
            Leave();
            link = connection;
            hosting = true;
            where = string.Join("  ", Lan.Addresses());
            myName = Clean(name, "Player");
            link.Received += FromGuest;
            link.Dropped += GuestLeft;
            NewMatch();
        }

        private Guest GuestAt(int seat) => guests.Values.FirstOrDefault(g => g.Seat == seat && g.Seated);

        private void FromGuest(int id, string json)
        {
            Message message = Parse(json);
            if (message == null)
                return;

            if (message.type == "join" && !guests.ContainsKey(id))
            {
                int seat = Enumerable.Range(1, Seats - 1).FirstOrDefault(s => guests.Values.All(g => g.Seat != s));
                if (seat == 0)
                {
                    link.Send(id, JsonUtility.ToJson(new Message { type = "full" }));
                    return;
                }

                guests[id] = new Guest { Seat = seat, Name = Unique(Clean(message.name, "Player")) };
                if (game.Street == Street.HandOver)
                    SeatGuests();
                Show();
            }
            else if (message.type == "act" && guests.TryGetValue(id, out Guest guest)
                     && guest.Seated && guest.Seat == game.Turn && message.turn == turnNumber
                     && Enum.IsDefined(typeof(ActionType), message.action))
            {
                game.Act((ActionType)message.action, message.raiseTo);
                Changed();
            }
        }

        /// <summary>Between hands, puts waiting guests into their seats with a full stack.</summary>
        private void SeatGuests()
        {
            foreach (Guest guest in guests.Values.Where(g => !g.Seated))
            {
                guest.Seated = true;
                game.Players[guest.Seat].Name = guest.Name;
                game.Players[guest.Seat].Chips = StartingChips;
                game.Players[guest.Seat].LastAction = "Joined";
            }
        }

        private void GuestLeft(int id)
        {
            if (!guests.TryGetValue(id, out Guest guest))
                return;

            guests.Remove(id);
            if (guest.Seated)
                game.Players[guest.Seat].Name = Names[guest.Seat]; // the computer takes the seat back
            botTimer = botDelay;
            Show();
        }

        private void SendViews()
        {
            foreach (KeyValuePair<int, Guest> pair in guests)
            {
                link.Send(pair.Key, JsonUtility.ToJson(new Message
                {
                    type = "view",
                    seat = pair.Value.Seat,
                    seated = pair.Value.Seated,
                    turn = turnNumber,
                    hand = handNumber,
                    view = game.View(pair.Value.Seat, pair.Value.Seated)
                }));
            }
        }

        // ---- joining ----

        public void StartJoining(Link connection, string name)
        {
            Leave();
            link = connection;
            joined = true;
            answered = false;
            myName = Clean(name, "Player");
            link.Connected += id => link.Send(id, JsonUtility.ToJson(new Message { type = "join", name = myName }));
            link.Received += FromHost;
            link.Dropped += id => LostHost(answered ? "The host closed the table." : "No table answered there.");
            actions.SetActive(false);
            deal.gameObject.SetActive(false);
            message.text = "Joining...";
        }

        private void FromHost(int id, string json)
        {
            Message update = Parse(json);
            if (update == null)
                return;

            if (update.type == "full")
            {
                LostHost("That table is full.");
                return;
            }

            if (update.type != "view" || update.view?.seats == null || update.view.seats.Length != Seats)
                return;

            if (update.hand != handNumber)
            {
                handNumber = update.hand;
                rewarded = false;
                banner.text = "";
                if (trophy != null)
                    Destroy(trophy);
                table.ClearDealt();
            }

            answered = true;
            seated = update.seated;
            turnNumber = update.turn;
            table.Dress(update.seat);
            game.Load(update.view);
            Show();
        }

        private void SendAction(ActionType action)
        {
            link.Send(0, JsonUtility.ToJson(new Message
            {
                type = "act", action = (int)action, raiseTo = raiseTo, turn = turnNumber
            }));
            actions.SetActive(false); // until the host answers
        }

        private void LostHost(string why)
        {
            Leave();
            NewMatch();
            notice = why;
            ShowRoom();
        }

        /// <summary>Closes any connection. The caller starts the next match.</summary>
        private void Leave()
        {
            link?.Dispose();
            link = null;
            guests.Clear();
            hosting = joined = seated = false;
            beacon?.Dispose();
            beacon = null;
            table.Dress(0);
        }

        private void OnDestroy()
        {
            beacon?.Dispose();
            link?.Dispose();
        }

        // ---- each frame ----

        private void UpdateOnline()
        {
            link?.Update();
            beacon?.Tick(Seats - 1 - guests.Count);

            if (!hosting || game.Turn <= 0 || GuestAt(game.Turn) == null)
            {
                waited = 0f;
                return;
            }

            // A guest who has wandered off must not hold up the table.
            waited += Time.deltaTime;
            if (waited >= SecondsToAct)
            {
                game.Act(game.ToCall(game.Players[game.Turn]) == 0 ? ActionType.CheckOrCall : ActionType.Fold);
                Changed();
            }
        }

        private void ShowRoom()
        {
            room.text = hosting ? $"Your table is open\n{where}\n{guests.Count} joined" : joined ? "At another player's table" : notice;
            SetText(online, link != null ? "Leave table" : "Play online");
            hostOwn.gameObject.SetActive(link == null);
            address.gameObject.SetActive(link == null);
        }

        // ---- the buttons ----

        private void BuildOnlineButtons(Transform canvas)
        {
            room = MakeText(canvas, Vector2.zero, new Vector2(155, 220), new Vector2(280, 80), 18, TextAnchor.LowerLeft);

            var corner = new GameObject("Online", typeof(RectTransform));
            corner.transform.SetParent(canvas, false);
            var spot = (RectTransform)corner.transform;
            spot.anchorMin = spot.anchorMax = Vector2.zero;
            spot.anchoredPosition = new Vector2(90, 38);
            online = MakeButton(spot, "Play online", 0, 150, () =>
            {
                if (link == null) PlayOnline(false);
                else
                {
                    Leave();
                    NewMatch();
                }
            });
            hostOwn = MakeButton(spot, "Host a table", 0, 150, () => PlayOnline(true));
            ((RectTransform)hostOwn.transform).anchoredPosition = new Vector2(0, 54); // above the other one
            address = BuildAddressBox(spot, new Vector2(0, 104));

            // A browser can do none of this.
            corner.SetActive(Lan.Supported);
            room.gameObject.SetActive(Lan.Supported);
        }

        /// <summary>Where to type a friend's address, for a table that cannot be found by itself.</summary>
        private InputField BuildAddressBox(Transform parent, Vector2 position)
        {
            var box = new GameObject("Address").AddComponent<Image>();
            box.transform.SetParent(parent, false);
            box.rectTransform.anchoredPosition = position;
            box.rectTransform.sizeDelta = new Vector2(150, 40);

            Text typed = MakeText(box.transform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(138, 30), 16, TextAnchor.MiddleLeft);
            typed.color = Color.black;
            typed.supportRichText = false;
            Text hint = MakeText(box.transform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(138, 30), 16, TextAnchor.MiddleLeft);
            hint.color = Color.gray;
            hint.text = "Friend's address";

            var field = box.gameObject.AddComponent<InputField>();
            field.textComponent = typed;
            field.placeholder = hint;
            field.characterLimit = 60;
            return field;
        }

        /// <summary>
        /// Hosting opens a new table. Otherwise joins the address typed in; with none typed, joins a table
        /// found with a free seat, or opens one if there is none.
        /// </summary>
        private async void PlayOnline(bool ownTable)
        {
            if (connecting)
                return;

            connecting = true;
            notice = "";
            online.interactable = hostOwn.interactable = false;
            try
            {
                string typed = address.text.Trim();
                IPAddress found = null;
                if (!ownTable && typed.Length > 0)
                {
                    found = Lan.Resolve(typed);
                    if (found == null)
                    {
                        room.text = "That is not an address.";
                        return;
                    }
                }
                else if (!ownTable)
                {
                    room.text = "Looking for a table...";
                    found = await Lan.Find(2.5f);
                    if (this == null)
                        return; // the game closed while looking
                }

                if (found == null)
                {
                    StartHosting(Link.Listen(Link.Settings(), NetworkEndpoint.AnyIpv4.WithPort(Lan.GamePort), false), null);
                    beacon = new Lan.Beacon(); // after starting, which clears any earlier one
                }
                else
                    StartJoining(Link.Connect(Link.Settings(), NetworkEndpoint.Parse(found.ToString(), Lan.GamePort), false), null);
                ShowRoom();
            }
            catch (Exception problem)
            {
                Debug.LogWarning(problem);
                room.text = "Could not open or join a table.";
            }
            finally
            {
                connecting = false;
                online.interactable = hostOwn.interactable = true;
            }
        }

        // ---- helpers ----

        private static Message Parse(string json)
        {
            try { return JsonUtility.FromJson<Message>(json); }
            catch (ArgumentException) { return null; }
        }

        /// <summary>Letters, digits and spaces only, so a name cannot restyle the screen.</summary>
        private static string Clean(string name, string fallback)
        {
            string kept = new string((name ?? "").Where(c => char.IsLetterOrDigit(c) || c == ' ').Take(12).ToArray()).Trim();
            return kept.Length > 0 ? kept : fallback;
        }

        private string Unique(string name)
        {
            var taken = new HashSet<string>(Names.Concat(guests.Values.Select(g => g.Name)).Append(myName),
                StringComparer.OrdinalIgnoreCase);
            string result = name;
            for (int i = 2; taken.Contains(result); i++)
                result = name + " " + i;
            return result;
        }
    }
}
