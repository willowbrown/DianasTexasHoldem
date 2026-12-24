using UnityEngine;

namespace HoldEm
{
    /// <summary>Your record, kept between games on this computer.</summary>
    public sealed class Record
    {
        public int HandsWon { get; private set; }
        public int TablesWon { get; private set; }
        public int BiggestPot { get; private set; }
        public int BestScore { get; private set; }

        public Record()
        {
            HandsWon = PlayerPrefs.GetInt("handsWon", 0);
            TablesWon = PlayerPrefs.GetInt("tablesWon", 0);
            BiggestPot = PlayerPrefs.GetInt("biggestPot", 0);
            BestScore = PlayerPrefs.GetInt("bestScore", -1);
        }

        public void WonHand(int amount, int score)
        {
            HandsWon++;
            BiggestPot = Mathf.Max(BiggestPot, amount);
            BestScore = Mathf.Max(BestScore, score);
            Save();
        }

        public void WonTable()
        {
            TablesWon++;
            Save();
        }

        public override string ToString() =>
            $"Hands won: {HandsWon}\n" +
            $"Biggest pot: {BiggestPot}\n" +
            $"Best winning hand: {(BestScore < 0 ? "-" : HandEvaluator.Describe(BestScore))}\n" +
            $"Tables won: {TablesWon}";

        private void Save()
        {
            PlayerPrefs.SetInt("handsWon", HandsWon);
            PlayerPrefs.SetInt("tablesWon", TablesWon);
            PlayerPrefs.SetInt("biggestPot", BiggestPot);
            PlayerPrefs.SetInt("bestScore", BestScore);
            PlayerPrefs.Save();
        }
    }

    /// <summary>Confetti and a trophy.</summary>
    public static class Celebration
    {
        public static void Confetti(int pieces)
        {
            var root = new GameObject("Confetti").transform;
            Color[] colours = { Color.red, Color.yellow, Color.cyan, Color.green, Color.magenta, Color.white };
            var materials = new Material[colours.Length];

            for (int i = 0; i < pieces; i++)
            {
                GameObject piece = Shape(PrimitiveType.Cube, root, Vector3.zero, new Vector3(0.14f, 0.02f, 0.22f));
                var renderer = piece.GetComponent<Renderer>();
                int c = i % colours.Length;
                if (materials[c] == null)
                    materials[c] = new Material(renderer.sharedMaterial) { color = colours[c] };
                renderer.sharedMaterial = materials[c];

                piece.transform.position = new Vector3(Random.Range(-6f, 6f), Random.Range(4f, 8f), Random.Range(-3.5f, 3.5f));
                piece.AddComponent<Falling>();
            }

            Object.Destroy(root.gameObject, 6f);
        }

        /// <summary>A gold cup that turns in the middle of the table.</summary>
        public static GameObject Trophy()
        {
            var root = new GameObject("Trophy");
            root.transform.position = new Vector3(0, 0, 1.5f);

            GameObject sample = Shape(PrimitiveType.Cube, root.transform, Vector3.zero, Vector3.zero);
            var gold = new Material(sample.GetComponent<Renderer>().sharedMaterial) { color = new Color(1f, 0.76f, 0.15f) };
            Object.Destroy(sample);

            void Part(PrimitiveType type, float x, float y, float wide, float tall, float deep)
            {
                GameObject part = Shape(type, root.transform, new Vector3(x, y, 0), new Vector3(wide, tall, deep));
                part.GetComponent<Renderer>().sharedMaterial = gold;
            }

            // Cylinders are two units tall, so their height here is half the real one.
            Part(PrimitiveType.Cylinder, 0, 0.1f, 1.1f, 0.1f, 1.1f);
            Part(PrimitiveType.Cylinder, 0, 0.55f, 0.25f, 0.4f, 0.25f);
            Part(PrimitiveType.Sphere, 0, 1.3f, 1.2f, 1.1f, 1.2f);
            Part(PrimitiveType.Cylinder, 0, 1.75f, 1.3f, 0.2f, 1.3f);
            for (int side = -1; side <= 1; side += 2)
            {
                Part(PrimitiveType.Cube, side * 0.72f, 1.75f, 0.36f, 0.13f, 0.13f);
                Part(PrimitiveType.Cube, side * 0.88f, 1.45f, 0.13f, 0.7f, 0.13f);
                Part(PrimitiveType.Cube, side * 0.68f, 1.15f, 0.45f, 0.13f, 0.13f);
            }

            root.AddComponent<Spinning>();
            return root;
        }

        private static GameObject Shape(PrimitiveType type, Transform parent, Vector3 position, Vector3 scale)
        {
            GameObject shape = GameObject.CreatePrimitive(type);
            Object.Destroy(shape.GetComponent<Collider>());
            shape.transform.SetParent(parent, false);
            shape.transform.localPosition = position;
            shape.transform.localScale = scale;
            return shape;
        }
    }

    public sealed class Falling : MonoBehaviour
    {
        private Vector3 spin;
        private float speed, sway;

        private void Start()
        {
            spin = Random.insideUnitSphere * 400f;
            speed = Random.Range(1.4f, 2.8f);
            sway = Random.Range(0f, 6f);
        }

        private void Update()
        {
            // Pieces come to rest on the felt.
            if (transform.position.y <= 0.03f)
                return;

            transform.position += new Vector3(Mathf.Sin(Time.time * 3f + sway) * 0.6f, -speed, 0) * Time.deltaTime;
            transform.Rotate(spin * Time.deltaTime);
        }
    }

    public sealed class Spinning : MonoBehaviour
    {
        private void Update() => transform.Rotate(0, 45f * Time.deltaTime, 0);
    }
}
