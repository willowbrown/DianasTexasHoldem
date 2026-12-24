using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace HoldEm
{
    /// <summary>The 3D room: table, players, cards, chips and name plates.</summary>
    public sealed class TableView : MonoBehaviour
    {
        private const float SeatX = 6.6f;
        private const float SeatZ = 4.1f;
        private const float FloorY = -3.6f;

        private static readonly Vector3 DeckSpot = new Vector3(-3.5f, 0, -0.1f);

        private readonly Dictionary<Color, Material> materials = new Dictionary<Color, Material>();
        /// <summary>Cards already on the table, so only new ones fly in.</summary>
        private readonly HashSet<string> dealt = new HashSet<string>();
        private Transform moving;
        private readonly List<GameObject> people = new List<GameObject>();
        private int dressedFor = -1;
        private Camera view;
        private Font font;
        public Sounds sounds;

        public void Build(Camera camera, Font uiFont)
        {
            view = camera;
            font = uiFont;

            var wood = new Color(0.33f, 0.18f, 0.08f);

            Block(transform, new Vector3(0, FloorY - 0.1f, 0), new Vector3(60, 0.2f, 60), new Color(0.16f, 0.12f, 0.14f));
            Disc(transform, "Rug", new Vector3(0, FloorY + 0.02f, 0), new Vector2(22, 17), 0.04f, new Color(0.36f, 0.08f, 0.1f));

            Disc(transform, "Foot", new Vector3(0, FloorY + 0.2f, 0), new Vector2(6, 4), 0.4f, wood);
            Disc(transform, "Pedestal", new Vector3(0, -2f, 0), new Vector2(2.6f, 1.8f), 3f, wood);
            Disc(transform, "Top", new Vector3(0, -0.4f, 0), new Vector2(15.4f, 10.2f), 0.5f, wood);
            Disc(transform, "Felt", new Vector3(0, -0.1f, 0), new Vector2(14.4f, 9.2f), 0.2f, new Color(0.05f, 0.4f, 0.2f));
            Ring("Cushion", 7.45f, 4.85f, 0.36f, new Color(0.12f, 0.07f, 0.05f));
            Ring("Betting line", 4.9f, 2.9f, 0.025f, new Color(0.85f, 0.75f, 0.4f));

            Dress(0);
        }

        /// <summary>
        /// Seats the five figures as seen from one chair, so that each keeps the same look for everyone.
        /// </summary>
        public void Dress(int viewer)
        {
            if (viewer == dressedFor)
                return;
            dressedFor = viewer;

            foreach (GameObject person in people)
                Destroy(person);
            people.Clear();

            for (int i = 1; i <= 5; i++)
            {
                // The figure for a chair; the host's chair borrows the look of the viewer's own.
                int chair = (viewer + i) % 6;
                Person(i, chair == 0 ? viewer : chair);
            }
        }

        /// <summary>Call before a new hand so every card is dealt afresh.</summary>
        public void ClearDealt() => dealt.Clear();

        /// <summary>Lays everything out again to match the game.</summary>
        public void Redraw(PokerGame game)
        {
            if (moving != null)
                Destroy(moving.gameObject);

            moving = new GameObject("Hand").transform;
            moving.SetParent(transform, false);

            // The rest of the pack.
            for (int i = 0; i < 8; i++)
                CardBody(moving, DeckSpot + Vector3.up * (0.025f + i * 0.042f), false);

            for (int i = 0; i < game.Board.Count; i++)
            {
                Transform card = MakeCard(game.Board[i], true, new Vector3((i - 2) * 1.2f, 0.025f, 0.3f), 1f, 0f);
                Deal(card, "board" + i, i < 3 ? i * 0.12f : 0f);
            }

            if (game.Pot > 0)
            {
                Chips(new Vector3(0, 0, 1.7f), game.Pot);
                Plate(new Vector3(0, 1.1f, 2.1f), "Pot " + game.Pot, 200, 40, Color.clear);
            }

            for (int i = 0; i < game.Players.Count; i++)
                DrawSeat(game, i);
        }

        private void DrawSeat(PokerGame game, int index)
        {
            Player p = game.Players[index];
            bool you = index == 0;
            Vector3 seat = Seat(index);

            if (p.InHand && p.Hole.Count == 2 && !p.Folded)
            {
                bool shown = you || (game.ShowdownReached && game.Street == Street.HandOver);
                float size = you ? 1.2f : 0.85f;
                float tilt = shown ? -25f : 0f;
                Vector3 centre = seat * (you ? 0.78f : 0.8f) + Vector3.up * (shown ? 0.4f * size : 0.025f);

                for (int c = 0; c < 2; c++)
                {
                    Transform card = MakeCard(p.Hole[c], shown,
                        centre + Vector3.right * ((c - 0.5f) * 1.08f * size), size, tilt);
                    Deal(card, "seat" + index + "-" + c, (c * 6 + index) * 0.07f);
                }
            }

            Color plate = game.Turn == index ? new Color(0.85f, 0.65f, 0.05f, 0.95f) : new Color(0, 0, 0, 0.75f);
            string text = $"{p.Name}  {p.Chips}\n{p.LastAction}";
            Vector3 platePosition = you ? new Vector3(-2.7f, 0.9f, -4.1f) : seat * 1.2f + Vector3.up * 3.35f;
            Plate(platePosition, text, 210, 74, plate);

            if (p.Chips > 0)
                Chips(you ? new Vector3(2.6f, 0, -3.5f) : seat * 0.88f + Side(seat) * 1.5f, p.Chips);

            if (p.Bet > 0)
            {
                Vector3 spot = seat * 0.55f;
                Chips(spot, p.Bet);
                Plate(spot + new Vector3(0, 0.9f, 0), p.Bet.ToString(), 90, 34, Color.clear);
            }

            if (game.Dealer == index)
            {
                Vector3 spot = seat * 0.66f - Side(seat) * 1.9f;
                Disc(moving, "Dealer", spot + Vector3.up * 0.08f, new Vector2(0.6f, 0.6f), 0.16f, Color.white);
                Plate(spot + Vector3.up * 0.45f, "<color=black>D</color>", 40, 34, Color.clear);
            }
        }

        /// <summary>Seat 0 is nearest the camera; the rest follow clockwise.</summary>
        private static Vector3 Seat(int index)
        {
            float angle = (270f - index * 60f) * Mathf.Deg2Rad;
            return new Vector3(Mathf.Cos(angle) * SeatX, 0, Mathf.Sin(angle) * SeatZ);
        }

        private static Vector3 Side(Vector3 seat) => Vector3.Cross(seat.normalized, Vector3.up);

        /// <summary>A player in a chair, facing the middle of the table, elbows on the cushion.</summary>
        private void Person(int index, int look)
        {
            Color[] shirts =
            {
                new Color(0.2f, 0.35f, 0.75f), new Color(0.75f, 0.45f, 0.1f), new Color(0.45f, 0.2f, 0.6f),
                new Color(0.1f, 0.55f, 0.55f), new Color(0.65f, 0.15f, 0.3f)
            };
            Color shirt = shirts[look - 1];
            Vector3 seat = Seat(index);
            var root = new GameObject("Player " + index).transform;
            root.SetParent(transform, false);
            people.Add(root.gameObject);
            // Sit them just clear of the cushion, and high enough to rest their arms on it.
            Vector3 outward = seat.normalized;
            float edge = 1f / Mathf.Sqrt(outward.x * outward.x / (7.81f * 7.81f) + outward.z * outward.z / (5.21f * 5.21f));
            root.localPosition = outward * (edge + 0.64f) + Vector3.up * 0.5f;
            root.localRotation = Quaternion.LookRotation(-seat);

            // Ada, Boris, Cleo, Dmitri, Edna.
            Color[] skins =
            {
                new Color(0.93f, 0.74f, 0.6f), new Color(0.55f, 0.36f, 0.24f), new Color(0.96f, 0.8f, 0.68f),
                new Color(0.82f, 0.6f, 0.44f), new Color(0.68f, 0.47f, 0.32f)
            };
            Color[] hairColours =
            {
                new Color(0.62f, 0.18f, 0.06f),  // red
                new Color(0.05f, 0.04f, 0.04f),  // black
                new Color(0.93f, 0.76f, 0.32f),  // blonde
                new Color(0.66f, 0.66f, 0.69f),  // silver
                new Color(0.33f, 0.18f, 0.08f)   // brown
            };
            Color skin = skins[look - 1];
            Color hair = hairColours[look - 1];

            // How each one rests their hands: distance from the middle, turn inwards,
            // how far each hand curls (degrees) and how much higher the right one sits.
            var poses = new (float apart, float turn, float leftCurl, float rightCurl, float lift)[]
            {
                (0.2f, 42f, 38f, 38f, 0.05f),   // fingers laced
                (0.3f, 18f, 75f, 75f, 0f),      // loose fists
                (0.22f, 50f, 22f, 30f, 0.11f),  // one hand over the other
                (0.44f, 14f, 28f, 34f, 0f),     // relaxed and apart
                (0.36f, 28f, 20f, 70f, 0f)      // one open, one curled
            };
            var pose = poses[look - 1];

            var chair = new Color(0.25f, 0.13f, 0.06f);
            var trousers = new Color(0.13f, 0.15f, 0.22f);
            var shoe = new Color(0.07f, 0.05f, 0.04f);

            Block(root, new Vector3(0, -1.7f, -0.2f), new Vector3(1.6f, 0.2f, 1.3f), chair);
            Block(root, new Vector3(0, -0.6f, -0.82f), new Vector3(1.5f, 2.2f, 0.18f), chair);
            for (int x = -1; x <= 1; x += 2)
                for (int z = -1; z <= 1; z += 2)
                    Block(root, new Vector3(x * 0.65f, -2.95f, z * 0.5f - 0.2f), new Vector3(0.18f, 2.4f, 0.18f), chair);

            // Trunk: hips, waist, chest and the line of the shoulders.
            Limb(root, new Vector3(-0.22f, -1.35f, -0.2f), new Vector3(0.22f, -1.35f, -0.2f), 0.6f, trousers);
            Limb(root, new Vector3(0, -1.15f, -0.2f), new Vector3(0, -0.2f, -0.18f), 0.72f, shirt);
            Shape(PrimitiveType.Sphere, "Chest", root, new Vector3(0, 0.1f, -0.15f), new Vector3(1.15f, 1.1f, 0.7f), shirt);
            Limb(root, new Vector3(-0.55f, 0.45f, -0.18f), new Vector3(0.55f, 0.45f, -0.18f), 0.42f, shirt);

            for (int x = -1; x <= 1; x += 2)
            {
                var shoulder = new Vector3(x * 0.66f, 0.45f, -0.15f);
                var elbow = new Vector3(x * 0.95f, -0.14f, 0.38f);
                var wrist = new Vector3(x * pose.apart, x < 0 ? 0.01f : 0.01f + pose.lift, 0.96f);

                Limb(root, shoulder, elbow, 0.32f, shirt);
                Shape(PrimitiveType.Sphere, "Elbow", root, elbow, Vector3.one * 0.33f, shirt);
                Limb(root, elbow, Vector3.Lerp(elbow, wrist, 0.8f), 0.25f, shirt);
                Limb(root, Vector3.Lerp(elbow, wrist, 0.82f), wrist, 0.2f, skin);

                Hand(root, wrist, x, pose.turn, x < 0 ? pose.leftCurl : pose.rightCurl, skin);

                var hip = new Vector3(x * 0.3f, -1.4f, -0.15f);
                var knee = new Vector3(x * 0.36f, -1.45f, 0.75f);
                var ankle = new Vector3(x * 0.36f, -3.8f, 0.8f);
                Limb(root, hip, knee, 0.46f, trousers);
                Limb(root, knee, ankle, 0.34f, trousers);
                Shape(PrimitiveType.Sphere, "Shoe", root, ankle + new Vector3(0, -0.14f, 0.16f), new Vector3(0.36f, 0.24f, 0.62f), shoe);
            }

            Limb(root, new Vector3(0, 0.55f, -0.15f), new Vector3(0, 1.05f, -0.08f), 0.3f, skin);
            Head(root, new Vector3(0, 1.4f, -0.05f), look, skin, hair);
        }

        /// <summary>A palm with jointed, curled fingers. Side is -1 for one hand and 1 for the other.</summary>
        private void Hand(Transform root, Vector3 wrist, int side, float turn, float curl, Color skin)
        {
            Quaternion facing = Quaternion.Euler(0, -side * turn, 0);
            Vector3 palm = wrist + facing * new Vector3(0, -0.01f, 0.13f);

            Transform flat = Shape(PrimitiveType.Sphere, "Palm", root, palm, new Vector3(0.26f, 0.15f, 0.29f), skin);
            flat.localRotation = facing;

            for (int f = 0; f < 4; f++)
            {
                // The little finger curls a touch more than the first.
                float bend = curl + (side > 0 ? f : 3 - f) * 5f;
                Vector3 knuckle = palm + facing * new Vector3((f - 1.5f) * 0.06f, 0.015f, 0.1f);
                Vector3 joint = knuckle + facing * (Quaternion.Euler(bend * 0.45f, 0, 0) * Vector3.forward * 0.09f);
                Vector3 tip = joint + facing * (Quaternion.Euler(bend * 1.5f, 0, 0) * Vector3.forward * 0.08f);

                Limb(root, knuckle, joint, 0.062f, skin);
                Limb(root, joint, tip, 0.054f, skin);
            }

            Vector3 thumbBase = palm + facing * new Vector3(-side * 0.1f, 0, -0.04f);
            Vector3 thumbJoint = thumbBase + facing * new Vector3(-side * 0.05f, -0.01f, 0.08f);
            Limb(root, thumbBase, thumbJoint, 0.08f, skin);
            Limb(root, thumbJoint, thumbJoint + facing * new Vector3(0, -0.03f, 0.08f), 0.065f, skin);
        }

        private void Head(Transform root, Vector3 at, int index, Color skin, Color hair)
        {
            void Ball(string part, float x, float y, float z, float wide, float tall, float deep, Color colour) =>
                Shape(PrimitiveType.Sphere, part, root, at + new Vector3(x, y, z), new Vector3(wide, tall, deep), colour);

            var lips = new Color(0.65f, 0.27f, 0.25f);

            Ball("Head", 0, 0, 0, 0.78f, 0.9f, 0.8f, skin);
            Ball("Nose", 0, -0.04f, 0.4f, 0.11f, 0.17f, 0.14f, skin);
            Ball("Mouth", 0, -0.22f, 0.355f, 0.24f, 0.06f, 0.07f, lips);

            for (int x = -1; x <= 1; x += 2)
            {
                Ball("Ear", x * 0.43f, -0.02f, 0.05f, 0.11f, 0.26f, 0.18f, skin);
                Ball("Inner ear", x * 0.485f, -0.02f, 0.06f, 0.02f, 0.13f, 0.08f, lips);
                Ball("White", x * 0.145f, 0.08f, 0.36f, 0.13f, 0.09f, 0.07f, Color.white);
                Ball("Pupil", x * 0.145f, 0.08f, 0.395f, 0.06f, 0.06f, 0.03f, new Color(0.1f, 0.07f, 0.05f));
                Ball("Brow", x * 0.15f, 0.17f, 0.37f, 0.18f, 0.04f, 0.07f, hair);
            }

            // Everyone has a crown of hair; the rest is each one's own style.
            Ball("Crown", 0, 0.24f, -0.07f, 0.84f, 0.56f, 0.84f, hair);
            Ball("Back hair", 0, 0.07f, -0.18f, 0.8f, 0.7f, 0.56f, hair);

            switch (index)
            {
                case 1: // long
                    Ball("Fall", 0, -0.3f, -0.27f, 0.84f, 0.9f, 0.35f, hair);
                    for (int x = -1; x <= 1; x += 2)
                        Ball("Lock", x * 0.34f, -0.34f, -0.17f, 0.18f, 0.72f, 0.26f, hair);
                    break;
                case 2: // short and spiked
                    for (int i = -2; i <= 2; i++)
                        Ball("Spike", i * 0.13f, 0.5f - Mathf.Abs(i) * 0.04f, 0.06f, 0.14f, 0.26f, 0.16f, hair);
                    break;
                case 3: // bun
                    Ball("Bun", 0, 0.5f, -0.22f, 0.4f, 0.36f, 0.4f, hair);
                    for (int x = -1; x <= 1; x += 2)
                        Ball("Lock", x * 0.34f, -0.24f, -0.12f, 0.13f, 0.34f, 0.2f, hair);
                    break;
                case 4: // beard and moustache
                    Ball("Beard", 0, -0.34f, 0.2f, 0.5f, 0.32f, 0.36f, hair);
                    Ball("Moustache", 0, -0.14f, 0.39f, 0.3f, 0.07f, 0.09f, hair);
                    break;
                case 5: // ponytail
                    Ball("Tie", 0, 0.14f, -0.46f, 0.2f, 0.2f, 0.2f, new Color(0.9f, 0.3f, 0.5f));
                    Limb(root, at + new Vector3(0, 0.1f, -0.52f), at + new Vector3(0, -0.6f, -0.62f), 0.24f, hair);
                    break;
            }
        }

        /// <summary>A rounded rod from one joint to the next.</summary>
        private void Limb(Transform parent, Vector3 from, Vector3 to, float thickness, Color colour)
        {
            Vector3 span = to - from;

            // Unity's capsule is two tall; the rounded ends overlap the joints.
            Transform limb = Shape(PrimitiveType.Capsule, "Limb", parent, (from + to) * 0.5f,
                new Vector3(thickness, (span.magnitude + thickness) * 0.5f, thickness), colour);
            limb.localRotation = Quaternion.FromToRotation(Vector3.up, span);
        }

        /// <summary>A rounded oval tube lying around the table.</summary>
        private void Ring(string ringName, float radiusX, float radiusZ, float thickness, Color colour)
        {
            const int Around = 96, Across = 12;
            var points = new Vector3[(Around + 1) * (Across + 1)];
            var triangles = new int[Around * Across * 6];

            for (int i = 0; i <= Around; i++)
            {
                float a = i * Mathf.PI * 2f / Around;
                var centre = new Vector3(Mathf.Cos(a) * radiusX, 0, Mathf.Sin(a) * radiusZ);
                Vector3 outward = new Vector3(Mathf.Cos(a) / radiusX, 0, Mathf.Sin(a) / radiusZ).normalized;

                for (int j = 0; j <= Across; j++)
                {
                    float b = j * Mathf.PI * 2f / Across;
                    points[i * (Across + 1) + j] = centre + (outward * Mathf.Cos(b) + Vector3.up * Mathf.Sin(b)) * thickness;
                }
            }

            int t = 0;
            for (int i = 0; i < Around; i++)
            {
                for (int j = 0; j < Across; j++)
                {
                    int here = i * (Across + 1) + j;
                    int next = here + Across + 1;
                    triangles[t++] = here; triangles[t++] = here + 1; triangles[t++] = next;
                    triangles[t++] = next; triangles[t++] = here + 1; triangles[t++] = next + 1;
                }
            }

            var mesh = new Mesh { vertices = points, triangles = triangles };
            mesh.RecalculateNormals();

            // Borrow a cube for its material, then give it the ring's shape.
            Transform ring = Shape(PrimitiveType.Cube, ringName, transform, Vector3.zero, Vector3.one, colour);
            ring.GetComponent<MeshFilter>().mesh = mesh;
        }

        private void Deal(Transform card, string key, float delay)
        {
            if (dealt.Add(key))
                card.gameObject.AddComponent<FlyingCard>().Begin(DeckSpot + Vector3.up * 0.6f, delay, sounds);
        }

        private Transform CardBody(Transform parent, Vector3 position, bool faceUp)
        {
            var root = new GameObject("Card").transform;
            root.SetParent(parent, false);
            root.localPosition = position;

            Block(root, Vector3.zero, new Vector3(1f, 0.04f, 1.4f),
                faceUp ? Color.white : new Color(0.55f, 0.1f, 0.15f));

            if (!faceUp)
                Block(root, new Vector3(0, 0.022f, 0), new Vector3(0.8f, 0.01f, 1.18f), new Color(0.75f, 0.25f, 0.28f));

            return root;
        }

        private Transform MakeCard(Card card, bool faceUp, Vector3 position, float size, float tilt)
        {
            Transform root = CardBody(moving, position, faceUp);
            root.localRotation = Quaternion.Euler(tilt, 0, 0);
            root.localScale = Vector3.one * size;

            if (faceUp)
            {
                Transform face = WorldCanvas(root, new Vector3(0, 0.03f, 0), Quaternion.Euler(90, 0, 0), 100, 140);
                string colour = card.IsRed ? "#c8101c" : "#101010";
                Label(face, $"<color={colour}>{card.RankText}\n{card.SuitText}</color>", 52, 100, 140);
            }

            return root;
        }

        /// <summary>One stack per chip value.</summary>
        private void Chips(Vector3 position, int amount)
        {
            int[] values = { 500, 100, 25, 5 };
            Color[] colours =
            {
                new Color(0.45f, 0.15f, 0.6f), new Color(0.08f, 0.08f, 0.08f),
                new Color(0.1f, 0.6f, 0.25f), new Color(0.8f, 0.1f, 0.1f)
            };

            int stack = 0;
            for (int v = 0; v < values.Length; v++)
            {
                int count = Mathf.Min(amount / values[v], 12);
                amount %= values[v];
                if (count == 0)
                    continue;

                Vector3 spot = position + new Vector3(stack % 2 * 0.5f, 0, stack / 2 * 0.5f);
                stack++;

                for (int i = 0; i < count; i++)
                {
                    Vector3 at = spot + Vector3.up * (0.04f + i * 0.085f);
                    Disc(moving, "Chip", at, new Vector2(0.46f, 0.46f), 0.075f, colours[v]);
                    Disc(moving, "Stripe", at, new Vector2(0.475f, 0.475f), 0.02f, Color.white);
                }
            }
        }

        /// <summary>A sign that always faces the camera.</summary>
        private void Plate(Vector3 position, string text, float width, float height, Color background)
        {
            Transform canvas = WorldCanvas(moving, position, view.transform.rotation, width, height);
            canvas.gameObject.AddComponent<FaceCamera>().view = view;

            if (background.a > 0)
            {
                var panel = new GameObject("Back").AddComponent<Image>();
                panel.transform.SetParent(canvas, false);
                panel.rectTransform.sizeDelta = new Vector2(width, height);
                panel.color = background;
            }

            Label(canvas, text, 26, width, height);
        }

        private Transform WorldCanvas(Transform parent, Vector3 position, Quaternion rotation, float width, float height)
        {
            var canvas = new GameObject("Canvas").AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;

            // Sharper text than the default one pixel per unit.
            canvas.gameObject.AddComponent<CanvasScaler>().dynamicPixelsPerUnit = 3;

            var rect = (RectTransform)canvas.transform;
            rect.SetParent(parent, false);
            rect.sizeDelta = new Vector2(width, height);
            rect.localPosition = position;
            rect.localRotation = rotation;
            rect.localScale = Vector3.one * 0.01f;
            return rect;
        }

        private void Label(Transform parent, string content, int size, float width, float height)
        {
            var label = new GameObject("Text").AddComponent<Text>();
            label.transform.SetParent(parent, false);
            label.rectTransform.sizeDelta = new Vector2(width, height);
            label.font = font;
            label.fontSize = size;
            label.fontStyle = FontStyle.Bold;
            label.alignment = TextAnchor.MiddleCenter;
            label.horizontalOverflow = HorizontalWrapMode.Overflow;
            label.verticalOverflow = VerticalWrapMode.Overflow;
            label.text = content;
        }

        private void Block(Transform parent, Vector3 position, Vector3 scale, Color colour)
        {
            Shape(PrimitiveType.Cube, "Block", parent, position, scale, colour);
        }

        private void Disc(Transform parent, string shapeName, Vector3 position, Vector2 across, float height, Color colour)
        {
            // Unity's cylinder is one unit across and two tall.
            Shape(PrimitiveType.Cylinder, shapeName, parent, position,
                new Vector3(across.x, height * 0.5f, across.y), colour);
        }

        private Transform Shape(PrimitiveType type, string shapeName, Transform parent, Vector3 position, Vector3 scale, Color colour)
        {
            GameObject shape = GameObject.CreatePrimitive(type);
            shape.name = shapeName;
            Destroy(shape.GetComponent<Collider>());
            shape.transform.SetParent(parent, false);
            shape.transform.localPosition = position;
            shape.transform.localScale = scale;

            var renderer = shape.GetComponent<Renderer>();
            if (!materials.TryGetValue(colour, out Material material))
            {
                material = new Material(renderer.sharedMaterial) { color = colour };
                materials[colour] = material;
            }
            renderer.sharedMaterial = material;
            return shape.transform;
        }
    }
}
