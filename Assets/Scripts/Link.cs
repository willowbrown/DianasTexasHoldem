using System;
using System.Collections.Generic;
using System.Text;
using Unity.Collections;
using Unity.Networking.Transport;
using Unity.Networking.Transport.Utilities;

namespace HoldEm
{
    /// <summary>Sends short text messages between the host and the players, reliably and in order.</summary>
    public sealed class Link : IDisposable
    {
        private const int LargestMessage = 16 * 1024;

        private NetworkDriver driver;
        private NetworkPipeline pipe;
        private readonly Dictionary<int, NetworkConnection> connections = new Dictionary<int, NetworkConnection>();
        private readonly Dictionary<int, Queue<byte[]>> waiting = new Dictionary<int, Queue<byte[]>>();
        private int nextId;

        public event Action<int> Connected;
        public event Action<int, string> Received;
        public event Action<int> Dropped;

        public static NetworkSettings Settings()
        {
            var settings = new NetworkSettings();
            settings.WithFragmentationStageParameters(payloadCapacity: LargestMessage);
            settings.WithNetworkConfigParameters(connectTimeoutMS: 500, maxConnectAttempts: 12); // give up after 6s
            return settings;
        }

        private Link(NetworkSettings settings, bool webSocket)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            driver = NetworkDriver.Create(new WebSocketNetworkInterface(), settings); // a browser has nothing else
#else
            driver = webSocket
                ? NetworkDriver.Create(new WebSocketNetworkInterface(), settings)
                : NetworkDriver.Create(new UDPNetworkInterface(), settings); // how the Windows game plays
#endif
            pipe = driver.CreatePipeline(typeof(FragmentationPipelineStage), typeof(ReliableSequencedPipelineStage));
        }

        public static Link Listen(NetworkSettings settings, NetworkEndpoint address, bool webSocket)
        {
            var link = new Link(settings, webSocket);
            if (link.driver.Bind(address) != 0 || link.driver.Listen() != 0)
            {
                link.Dispose();
                throw new InvalidOperationException("The table could not be opened.");
            }
            return link;
        }

        /// <summary>Connected fires when the host answers; Dropped if it never does.</summary>
        public static Link Connect(NetworkSettings settings, NetworkEndpoint host, bool webSocket)
        {
            var link = new Link(settings, webSocket);
            link.Add(link.driver.Connect(host));
            return link;
        }

        private int Add(NetworkConnection connection)
        {
            int id = nextId++;
            connections[id] = connection;
            waiting[id] = new Queue<byte[]>();
            return id;
        }

        public void Send(int id, string message)
        {
            if (waiting.TryGetValue(id, out Queue<byte[]> queue))
                queue.Enqueue(Encoding.UTF8.GetBytes(message));
        }

        public void Drop(int id)
        {
            if (!connections.TryGetValue(id, out NetworkConnection connection))
                return;
            connection.Disconnect(driver);
            connections.Remove(id);
            waiting.Remove(id);
        }

        /// <summary>Call every frame.</summary>
        public void Update()
        {
            if (!driver.IsCreated)
                return;

            driver.ScheduleUpdate().Complete();

            NetworkConnection incoming;
            while (driver.Listening && (incoming = driver.Accept()) != default)
            {
                int id = Add(incoming); // must happen whether or not anyone is listening
                Connected?.Invoke(id);
            }

            foreach (int id in new List<int>(connections.Keys))
                Read(id);

            if (!driver.IsCreated) // a handler may have closed the link
                return;

            foreach (KeyValuePair<int, NetworkConnection> pair in connections)
                Flush(pair.Value, waiting[pair.Key]);

            driver.ScheduleFlushSend(default).Complete();
        }

        private void Read(int id)
        {
            while (driver.IsCreated && connections.TryGetValue(id, out NetworkConnection connection))
            {
                NetworkEvent.Type type = driver.PopEventForConnection(connection, out DataStreamReader reader);
                if (type == NetworkEvent.Type.Empty)
                    return;

                if (type == NetworkEvent.Type.Connect)
                {
                    Connected?.Invoke(id);
                }
                else if (type == NetworkEvent.Type.Data)
                {
                    var bytes = new NativeArray<byte>(reader.Length, Allocator.Temp);
                    reader.ReadBytes(bytes);
                    Received?.Invoke(id, Encoding.UTF8.GetString(bytes.ToArray()));
                }
                else
                {
                    connections.Remove(id);
                    waiting.Remove(id);
                    Dropped?.Invoke(id);
                }
            }
        }

        private void Flush(NetworkConnection connection, Queue<byte[]> queue)
        {
            if (driver.GetConnectionState(connection) != NetworkConnection.State.Connected)
                return;

            // Anything the network cannot take yet stays queued for the next frame.
            while (queue.Count > 0)
            {
                byte[] message = queue.Peek();
                if (driver.BeginSend(pipe, connection, out DataStreamWriter writer, message.Length) != 0)
                    return;

                var bytes = new NativeArray<byte>(message, Allocator.Temp);
                writer.WriteBytes(bytes);
                if (driver.EndSend(writer) < 0)
                    return;
                queue.Dequeue();
            }
        }

        public void Dispose()
        {
            if (!driver.IsCreated)
                return;

            foreach (NetworkConnection connection in connections.Values)
                connection.Disconnect(driver);
            driver.ScheduleUpdate().Complete(); // sends the goodbyes, so the others know at once
            driver.Dispose();
            connections.Clear();
            waiting.Clear();
        }
    }
}
