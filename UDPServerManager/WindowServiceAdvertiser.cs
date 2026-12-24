using Makaretu.Dns;

public class WindowsServiceAdvertiser(string serviceName = "DAIRemote Desktop", int port = 9416) : IDisposable
{
    private readonly object gate = new();
    private MulticastService? mdns;
    private ServiceDiscovery? discovery;

    // Safe to call again while advertising.
    public void StartAdvertising()
    {
        lock (gate)
        {
            if (mdns != null)
            {
                return;
            }

            var profile = new ServiceProfile(serviceName, "_daidesktop._tcp", (ushort)port);
            profile.AddProperty("description", "DAIRemote gesture control service");
            profile.AddProperty("version", "1.0");
            profile.AddProperty("platform", Environment.OSVersion.Platform.ToString());

            mdns = new MulticastService();
            discovery = new ServiceDiscovery(mdns);
            discovery.Advertise(profile);
            mdns.Start();
        }
    }

    public void StopAdvertising()
    {
        lock (gate)
        {
            discovery?.Dispose();
            mdns?.Dispose();
            discovery = null;
            mdns = null;
        }
    }

    public void Dispose() => StopAdvertising();
}