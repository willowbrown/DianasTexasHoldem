using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem.UI;
#endif

namespace HoldEm
{
    /// <summary>Runs the match: the buttons, the bots' turns and the screen. Seat 0 is you.</summary>
    public sealed partial class HoldEmGame : MonoBehaviour
    {
        private const int StartingChips = 1000;

        [Tooltip("Seconds each bot appears to think.")]
        public float botDelay = 0.9f;

        private PokerGame game;
        private Bot[] bots;
        private TableView table;
        private Font font;

        private Text log;
        private Text message;
        private GameObject actions;
        private Button call, raise, less, more, allIn, deal;
        private int raiseTo;
        private float botTimer;
        private Sounds sounds;
        private int lastPot;
        private Record record;
        private Text stats, banner;
        private GameObject trophy;
        private float bannerTimer;
        private bool rewarded;

        public PokerGame Game => game;

        /// <summary>So Play works in any scene, such as the empty one Unity opens at first.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void StartInAnyScene()
        {
            if (FindAnyObjectByType<HoldEmGame>() == null)
                new GameObject("Hold'em").AddComponent<HoldEmGame>();
        }

        private void Start()
        {
            font = Resources.Load<Font>("Fonts/LiberationSans"); // has the card suits on every platform
            Camera view = SetUpScene();

            table = new GameObject("Table").AddComponent<TableView>();
            table.Build(view, font);

            if (FindAnyObjectByType<AudioListener>() == null)
                view.gameObject.AddComponent<AudioListener>();
            sounds = gameObject.AddComponent<Sounds>();
            record = new Record();
            Application.runInBackground = true; // a host's game must not stall behind other windows
            table.sounds = sounds;

            BuildControls();
            NewMatch();
        }

        public void NewMatch()
        {
            if (trophy != null)
                Destroy(trophy);

            if (Guesting)
                return;

            game = new PokerGame(Names, StartingChips);
            // The opponents misread their own cards somewhat, which makes them easier to beat.
            const double Misjudge = 0.3;
            bots = new[]
            {
                null,
                new Bot(0.8, 0.4, 0.02, misjudge: Misjudge),   // careful
                new Bot(0.3, 0.8, 0.10, misjudge: Misjudge),   // wild
                new Bot(0.5, 0.5, 0.05, misjudge: Misjudge),   // steady
                new Bot(0.2, 0.2, 0.03, misjudge: Misjudge),   // calls too much
                new Bot(0.6, 0.9, 0.07, misjudge: Misjudge)    // pushy
            };
            // Against the computer alone you start with a bigger stack; with friends, all are equal.
            if (!hosting)
                game.Players[0].Chips = 2 * StartingChips;
            if (hosting)
            {
                game.Players[0].Name = myName;
                foreach (Guest guest in guests.Values)
                    guest.Seated = false;
                SeatGuests();
            }
            Deal();
        }

        public void Deal()
        {
            if (Guesting)
                return;
            if (hosting)
                SeatGuests();
            if (!game.CanStartHand)
                return;

            rewarded = false;
            handNumber++;
            banner.text = "";
            table.ClearDealt();
            game.StartHand();
            Changed();
        }

        private bool MatchOver => game.Street == Street.HandOver && ((link == null && game.Players[0].Chips == 0) || !game.CanStartHand);

        private void Update()
        {
            if (bannerTimer > 0f && (bannerTimer -= Time.deltaTime) <= 0f)
                banner.text = "";

            UpdateOnline();

            if (game == null || Guesting || game.Turn <= 0 || GuestAt(game.Turn) != null)
                return;

            botTimer -= Time.deltaTime;
            if (botTimer > 0f)
                return;

            (ActionType action, int to) = bots[game.Turn].Decide(game);
            game.Act(action, to);
            Changed();
        }

        private void Play(ActionType action)
        {
            if (game.Turn != 0 || !actions.activeSelf)
                return;

            if (Guesting)
            {
                SendAction(action);
                return;
            }
            game.Act(action, raiseTo);
            Changed();
        }

        private void Changed()
        {
            turnNumber++;
            Show();
        }

        /// <summary>Redraws everything and, when hosting, tells the guests.</summary>
        private void Show()
        {
            botTimer = botDelay;
            PlaySounds();

            bool yourTurn = game.Turn == 0 && (!Guesting || seated);
            actions.SetActive(yourTurn);
            deal.gameObject.SetActive(game.Street == Street.HandOver && !Guesting);

            if (yourTurn)
            {
                Player you = game.Players[0];
                raiseTo = game.MinRaiseTo(you);
                int toCall = game.ToCall(you);
                SetText(call, toCall == 0 ? "Check" : "Call " + toCall);
                ShowRaise();
            }

            SetText(deal, MatchOver ? "New game" : "Next hand");
            message.text = Status();
            log.text = string.Join("\n", game.Log.Skip(Mathf.Max(0, game.Log.Count - 9)));
            table.Redraw(game);
            Reward();
            stats.text = record.ToString();
            ShowRoom();
            if (hosting)
                SendViews();
        }

        /// <summary>Marks your wins and losses: once for each hand.</summary>
        private void Reward()
        {
            if (game.Street != Street.HandOver || rewarded || (Guesting && !seated))
                return;
            rewarded = true;

            bool wonHand = false;
            foreach (HandResult result in game.Results.Where(r => r.Winner == game.Players[0]))
            {
                wonHand = true;
                record.WonHand(result.Amount, result.Score);
                if (result.Bonus > 0)
                {
                    Announce($"{HandEvaluator.Describe(result.Score).ToUpper()}!  +{result.Bonus} bonus", 5f);
                    Celebration.Confetti(160);
                    sounds.Chips(10);
                }
            }

            bool champion = !game.CanStartHand && game.Players[0].Chips > 0;
            if (champion)
            {
                record.WonTable();
                Announce("CHAMPION OF THE TABLE!", float.MaxValue);
                trophy = Celebration.Trophy();
                Celebration.Confetti(400);
            }

            if (wonHand || champion)
                sounds.Win(champion);
            else if (game.Players[0].Live) // stayed to the end and was beaten; folding is not losing
                sounds.Lose();
        }

        private void Announce(string text, float seconds)
        {
            banner.text = text;
            bannerTimer = seconds;
        }

        private void PlaySounds()
        {
            if (game.Pot > lastPot)
                sounds.Chips(Mathf.Clamp(1 + (game.Pot - lastPot) / 60, 1, 6));
            else if (game.Street == Street.HandOver && lastPot > 0)
                sounds.Chips(8); // the winner rakes in the pot

            if (game.Log.Count > 0 && game.Log[game.Log.Count - 1].EndsWith(": Fold"))
                sounds.Card();

            lastPot = game.Pot;
        }

        private string Status()
        {
            if (Guesting && !seated) return "You'll be dealt in at the next hand.";

            if (game.Street != Street.HandOver)
            {
                if (game.Turn == 0) return "Your turn";
                return game.Players[0].Folded ? "You folded" : game.Players[game.Turn].Name + " is thinking...";
            }

            if (game.Players[0].Chips == 0) return "You're out of chips.";
            if (!game.CanStartHand) return "You won the whole table!";

            // The last lines of the log say who took the pot.
            List<string> results = game.Log.Where(line => line.Contains(" won ") || line.Contains(" bonus ")).ToList();
            return string.Join("   ", results);
        }

        private void ChangeRaise(int step)
        {
            Player you = game.Players[0];
            raiseTo = Mathf.Clamp(raiseTo + step, game.MinRaiseTo(you), game.MaxRaiseTo(you));
            ShowRaise();
        }

        private void ShowRaise()
        {
            Player you = game.Players[0];
            bool allowed = game.CanRaise(you);
            raise.interactable = less.interactable = more.interactable = allIn.interactable = allowed;
            SetText(raise, raiseTo >= game.MaxRaiseTo(you) ? "All in " + raiseTo : "Raise to " + raiseTo);
        }

        private Camera SetUpScene()
        {
            Camera view = Camera.main;
            if (view == null)
            {
                view = new GameObject("Main Camera").AddComponent<Camera>();
                view.tag = "MainCamera";
            }

            view.fieldOfView = 46f;
            if (view.GetComponent<OrbitCamera>() == null)
                view.gameObject.AddComponent<OrbitCamera>();
            view.clearFlags = CameraClearFlags.SolidColor;
            view.backgroundColor = new Color(0.08f, 0.08f, 0.1f);

            Light sun = FindAnyObjectByType<Light>();
            if (sun == null)
            {
                sun = new GameObject("Light").AddComponent<Light>();
                sun.type = LightType.Directional;
            }
            sun.transform.rotation = Quaternion.Euler(52, -35, 0);
            sun.shadows = LightShadows.Soft;
            sun.intensity = 0.85f;

            var lamp = new GameObject("Table lamp").AddComponent<Light>();
            lamp.type = LightType.Point;
            lamp.transform.position = new Vector3(0, 5f, 0);
            lamp.color = new Color(1f, 0.9f, 0.7f);
            lamp.range = 14f;
            lamp.intensity = 0.8f;
            QualitySettings.shadowDistance = 60f;

            if (FindAnyObjectByType<EventSystem>() == null)
            {
                var events = new GameObject("EventSystem", typeof(EventSystem));
#if ENABLE_INPUT_SYSTEM
                events.AddComponent<InputSystemUIInputModule>().AssignDefaultActions();
#else
                events.AddComponent<StandaloneInputModule>();
#endif
            }

            return view;
        }

        private void BuildControls()
        {
            var canvas = new GameObject("Controls").AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvas.gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280, 720);
            scaler.matchWidthOrHeight = 0.5f;
            canvas.gameObject.AddComponent<GraphicRaycaster>();

            message = MakeText(canvas.transform, new Vector2(0.5f, 1), new Vector2(0, -28), new Vector2(1200, 36), 24, TextAnchor.MiddleCenter);
            log = MakeText(canvas.transform, new Vector2(0, 1), new Vector2(150, -150), new Vector2(280, 190), 15, TextAnchor.UpperLeft);

            stats = MakeText(canvas.transform, new Vector2(1, 1), new Vector2(-130, -60), new Vector2(230, 90), 15, TextAnchor.UpperRight);
            banner = MakeText(canvas.transform, new Vector2(0.5f, 1), new Vector2(0, -75), new Vector2(900, 60), 36, TextAnchor.MiddleCenter);
            banner.color = new Color(1f, 0.85f, 0.2f);
            banner.fontStyle = FontStyle.Bold;

            actions = new GameObject("Actions", typeof(RectTransform));
            actions.transform.SetParent(canvas.transform, false);
            var bar = (RectTransform)actions.transform;
            bar.anchorMin = bar.anchorMax = new Vector2(0.5f, 0);
            bar.anchoredPosition = new Vector2(0, 38);

            MakeButton(bar, "Fold", -330, 130, () => Play(ActionType.Fold));
            call = MakeButton(bar, "Check", -185, 140, () => Play(ActionType.CheckOrCall));
            less = MakeButton(bar, "-", -80, 50, () => ChangeRaise(-PokerGame.BigBlind));
            raise = MakeButton(bar, "Raise", 45, 180, () => Play(ActionType.Raise));
            more = MakeButton(bar, "+", 170, 50, () => ChangeRaise(PokerGame.BigBlind));
            allIn = MakeButton(bar, "Max", 250, 90, () => ChangeRaise(game.MaxRaiseTo(game.Players[0])));

            var dealSpot = new GameObject("DealSpot", typeof(RectTransform));
            dealSpot.transform.SetParent(canvas.transform, false);
            var spot = (RectTransform)dealSpot.transform;
            spot.anchorMin = spot.anchorMax = new Vector2(0.5f, 0);
            spot.anchoredPosition = new Vector2(0, 38);
            deal = MakeButton(spot, "Next hand", 0, 200, () =>
            {
                if (MatchOver) NewMatch();
                else Deal();
            });

            BuildOnlineButtons(canvas.transform);
        }

        private Text MakeText(Transform parent, Vector2 anchor, Vector2 position, Vector2 size, int fontSize, TextAnchor align)
        {
            var label = new GameObject("Text").AddComponent<Text>();
            label.transform.SetParent(parent, false);
            label.rectTransform.anchorMin = label.rectTransform.anchorMax = anchor;
            label.rectTransform.anchoredPosition = position;
            label.rectTransform.sizeDelta = size;
            label.font = font;
            label.fontSize = fontSize;
            label.alignment = align;
            label.raycastTarget = false;
            return label;
        }

        private Button MakeButton(Transform parent, string caption, float x, float width, UnityEngine.Events.UnityAction onClick)
        {
            var image = new GameObject(caption).AddComponent<Image>();
            image.transform.SetParent(parent, false);
            image.rectTransform.anchoredPosition = new Vector2(x, 0);
            image.rectTransform.sizeDelta = new Vector2(width, 48);
            image.color = new Color(0.9f, 0.9f, 0.88f);

            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.onClick.AddListener(onClick);

            Text label = MakeText(image.transform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(width, 48), 20, TextAnchor.MiddleCenter);
            label.color = Color.black;
            label.text = caption;
            return button;
        }

        private static void SetText(Button button, string text) => button.GetComponentInChildren<Text>().text = text;
    }
}
