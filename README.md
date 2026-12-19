# LgSerialClient

An independent C# 14 library for formatting LG television RS-232 commands and decoding acknowledgements. It targets .NET 10 and .NET Framework 4.7.2 and has no external runtime dependencies. Bring your own serial transport.

Install with `dotnet add package LgSerialClient`.

```csharp
using LgSerial.Client;

var protocol = new LgSerialProtocol(setId: 1);
// Write this string to your serial transport.
string command = protocol.SetPower(true);
// Feed received ASCII text into the same protocol instance.
foreach (LgResponse reply in protocol.Receive("a 01 OK01x"))
{
    Console.WriteLine($"{reply.Command}: {reply.Accepted}, value {reply.Value}");
}
```

The protocol supports power, mute, volume, HDMI selection and audio remote keys. It handles fragmented replies, combined replies and echoed command lines. Each instance tracks its own Set ID and partial receive buffer. Pass serial receive data to `Receive` in order on a single receiving thread. The caller is responsible for writing commands, timeouts and correlating replies with requests.

LG televisions commonly use ASCII at 9600 baud, 8 data bits, no parity and one stop bit. Check the external control documentation for your particular television before selecting a baud rate, connector or command. The driver does not assume an accepted HDMI identifier represents a visible picture.

[API and usage documentation](https://oznetmaster.github.io/LgSerialClient/) · [Attributions](ATTRIBUTIONS.md) · [MIT license](LICENSE)
