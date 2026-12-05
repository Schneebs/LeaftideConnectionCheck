# Leaftide Connection Check

A small troubleshooter for players of the Infinite Leaftide server who can't connect or keep getting disconnected.

**Status: not released yet.** The network, VPN, Wi-Fi/wired and game window checks are written; the game file and
plugin checks and the download button on the web portal are still to come. Until the first release, the
**Connection History** page on the Infinite Leaftide web portal already explains each disconnect and, where the
evidence is clear, what is most likely wrong and what to try.

## What it will do

You download it from your own Connection History page, run it once, and read the results there. It checks your side
of the connection, which the server can't see:

- whether the server's answers reach your game, from the game's own network port and from a few others
- packet loss and round-trip time to the server
- whether a VPN is active, whether you're on Wi-Fi or wired, and whether the server's name resolves
- leftover or frozen game windows (it offers to close them, and asks first)
- whether your game files match the server's version
- which Decal plugins are enabled, compared with a list of known problem plugins

The network test sends the same "server list ping" that server trackers use: the server answers it without
creating a session or touching any account.

## What it will never do

- read launcher password files, or ask for any password
- change your router, Windows network settings or firewall
- delete your files (apart from its own downloaded copy), or install anything
- send anything before you have seen the full report, or send it anywhere except your own Connection History page
- give the server any extra access: its one-time link only lets it post its report to your page

Every fix is a button you confirm, and it runs on your own computer under your own Windows account. The program
removes itself when you close it.

## Verifying a download

Every release is built from this repository by GitHub Actions, never on someone's computer. Every player gets
exactly the same file: your personal link is only in the file name. Each release lists the commit it was built from
and the file's SHA-256 checksum, so you can check that your download matches this source:

```powershell
Get-FileHash .\LeaftideCheck-*.exe -Algorithm SHA256
```

## Building it yourself

```powershell
dotnet test tests/LeaftideCheck.Tests -c Release
```

```powershell
dotnet run --project src/LeaftideCheck -- --server your.game.server --port 9000
```

## License

MIT, see [LICENSE](LICENSE).
