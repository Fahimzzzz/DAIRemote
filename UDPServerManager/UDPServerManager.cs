using System.Net;
using System.Net.Sockets;
using System.Text;
using UDPServerManager;

namespace UDPServerManagerForm;

// Transport and session state. CommandDispatcher executes the commands.
public class UDPServerHost : IDisposable
{
    private const int ServerPort = 9416;
    private readonly UdpClient udpServer = new(ServerPort);
    private readonly WindowsServiceAdvertiser advertiser = new("DAIRemote Desktop", ServerPort);
    private readonly DeviceHistoryManager devices = new();
    private readonly CommandDispatcher dispatcher;
    private readonly Func<string, string, string, DialogResult> prompt;
    private IPEndPoint remoteEP = new(IPAddress.Any, 0);
    private string? clientAddress;
    private DateTime lastHeartbeatTime;
    private TimeSpan heartbeatTimeout;
    private volatile bool disposed;

    public UDPServerHost(Func<string, string, string, DialogResult>? prompt = null)
    {
        this.prompt = prompt ?? ConnectionPromptForm.ShowConnectionPrompt;
        dispatcher = new CommandDispatcher(Send);
    }

    public void SetLastHeartbeat(DateTime time) => lastHeartbeatTime = time;
    public DateTime GetLastHeartbeat() => lastHeartbeatTime;
    public void SetHeartbeatTimeout(TimeSpan time) => heartbeatTimeout = time;
    public TimeSpan GetHeartbeatTimeout() => heartbeatTimeout;
    public bool IsClient(string ipAddress) => clientAddress == ipAddress;

    public string? ExtractDeviceName(string handshakeMessage)
    {
        int byIndex = handshakeMessage.IndexOf("by ", StringComparison.Ordinal);
        return byIndex >= 0 ? handshakeMessage[(byIndex + 3)..].Trim() : null;
    }

    public Task HostUDPServer() =>
        Task.Factory.StartNew(Run, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);

    private void Run()
    {
        SetHeartbeatTimeout(TimeSpan.FromSeconds(30));
        Advertise();

        while (!disposed)
        {
            try
            {
                // A short timeout lets an idle session expire on time.
                udpServer.Client.ReceiveTimeout = 1000;
                byte[] data = udpServer.Receive(ref remoteEP);
                Handle(Encoding.ASCII.GetString(data));
            }
            // ConnectionReset: Windows reports that an earlier reply reached a closed port.
            catch (SocketException e) when (e.SocketErrorCode is SocketError.TimedOut or SocketError.ConnectionReset)
            {
            }
            catch (Exception e)
            {
                if (!disposed)
                {
                    Console.WriteLine("UDP server error: " + e.Message);
                    Thread.Sleep(100);
                }
            }

            if (clientAddress != null && DateTime.Now - GetLastHeartbeat() > GetHeartbeatTimeout())
            {
                Disconnect();
            }
        }
    }

    private void Handle(string message)
    {
        string ip = remoteEP.Address.ToString();
        bool fromClient = IsClient(ip);

        // Skip the disk read for the connected client, which sends at a high rate.
        if (!fromClient && devices.IsDeviceBlocked(ip))
        {
            return;
        }

        if (message.StartsWith("Hello, I'm", StringComparison.Ordinal) || message.StartsWith("Hello, DAI", StringComparison.Ordinal))
        {
            Send("Hello, I'm " + Environment.MachineName);
        }
        else if (message.StartsWith("Connection requested", StringComparison.Ordinal))
        {
            Approve(ip, ExtractDeviceName(message) ?? "Unknown device");
        }
        else if (message.Equals("DroidHeartBeat", StringComparison.OrdinalIgnoreCase))
        {
            if (fromClient)
            {
                SetLastHeartbeat(DateTime.Now);
                Send("HeartBeat Ack");
            }
            else if (clientAddress == null)
            {
                Send("ReconnectRequired");
            }
        }
        else if (fromClient)
        {
            if (message.Equals("Shutdown requested", StringComparison.OrdinalIgnoreCase))
            {
                Disconnect();
            }
            else
            {
                dispatcher.Execute(message);
            }
        }
    }

    private void Approve(string ip, string deviceName)
    {
        Send("Wait");

        if (!devices.SearchDeviceHistory(ip))
        {
            DialogResult choice = prompt(ip, remoteEP.Port.ToString(), deviceName);
            if (choice == DialogResult.Cancel)
            {
                devices.BlockDevice(ip, deviceName);
                Send("Blocked");
                return;
            }
            if (choice != DialogResult.Yes)
            {
                Send("Denied");
                return;
            }
            devices.SaveDeviceHistory(ip, deviceName);
        }

        clientAddress = ip;
        SetLastHeartbeat(DateTime.Now);
        advertiser.StopAdvertising();
        Send("Approved");

        // The first call is slow, so warm the audio manager before the first volume command.
        _ = Task.Run(AudioManager.AudioDeviceManager.GetInstance);
    }

    private void Disconnect()
    {
        clientAddress = null;
        Advertise();
    }

    private void Advertise()
    {
        try
        {
            if (!disposed)
            {
                advertiser.StartAdvertising();
            }
        }
        catch (Exception e)
        {
            // Direct connections still work without mDNS.
            Console.WriteLine("mDNS error: " + e.Message);
        }
    }

    private void Send(string message)
    {
        byte[] data = Encoding.ASCII.GetBytes(message);
        udpServer.Send(data, data.Length, remoteEP);
    }

    public void Dispose()
    {
        disposed = true;
        udpServer.Dispose(); // Unblocks Receive.
        advertiser.Dispose();
    }
}