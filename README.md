<p align="center">
  <img src="assets/brand/banner.svg" width="100%" alt="pipe-a-boo — Windows named pipe viewer">
</p>

# pipe-a-boo

**An offline viewer for recorded Windows named pipe data.** Open a folder of recordings, narrow the list to one pipe or process, and inspect the bytes in a record.

**Project status — early development.** This fork starts with the original Luigi viewer. The new interface and comparison feature are planned. There is no pipe-a-boo release yet. Executables in the inherited folders are historical upstream files.

## Why compare records?

Suppose a Windows service responds differently after a client update. You have two recordings of the same operation. Which bytes changed?

The planned **Compare** view will put two records side by side and highlight differences at matching offsets. This example uses synthetic data.

| Payload offset | Record A | Record B | Result |
| --- | --- | --- | --- |
| `0x00–01` | `48 00` | `48 00` | Same |
| `0x02` | `69` | `6F` | Changed |
| `0x03` | `00` | `00` | Same |
| `0x04–05` | — | `21 00` | Only in B |

That's one changed byte and two extra bytes. The viewer will compare raw payloads without guessing message boundaries or protocol fields. An insertion can make every following offset look different.

## What's here

| Component | Status |
| --- | --- |
| [Luigi](Luigi/) | Upstream WPF viewer with folder import, pipe name and PID filters, and hex and ASCII inspection |
| [Mario](Mario/) | Original recording component, retained for provenance and outside this fork's development scope |
| [Brand assets](assets/brand/) | SVG mascot, banner and comparison icon |
| Reader improvements | Planned per-file errors, accurate payload lengths and clean folder replacement |
| Inspector improvements | Planned search and UTF-8 and UTF-16LE text views |
| Compare | Planned manual comparison of two selected records |

## Working with recordings

Luigi looks for `MAR*.tmp` files in the selected directory. Each record carries a process ID, a performance counter value, a pipe name and the recorded bytes. The counter is not a wall-clock timestamp. A record alone cannot establish both endpoints or the direction of a conversation.

In a working build of Luigi, choose **Open Folder**, right-click a pipe name or process ID to filter, then select a row to inspect its bytes. Use **Clear Filters** to return to the full list. In this legacy version, **Size** includes the file header and pipe name. Open a fresh instance before switching datasets to avoid mixing rows.

Keep real captures local. If you report a parsing problem, provide a minimal synthetic example and the expected result. Exclude real payloads, personal paths and sensitive pipe names.

## Development

The existing [Luigi project](Luigi/LuigiWPF.csproj) targets .NET Framework 4.5.2 and uses legacy NuGet targets. Its build has not yet been verified for this fork. Windows is required to run the WPF interface. The planned standalone C# reader and comparison tests will run independently of WPF.

Contributions should address one observable viewer behavior at a time. For a fix, include a reproducible input, expected output and a regression test where possible.

## Credits and license

pipe-a-boo is a viewer-focused fork of [OmerYa/Named-Pipe-Sniffer](https://github.com/OmerYa/Named-Pipe-Sniffer). The original project supplied Mario, Luigi and the recording format. Luigi's About screen credits **Omer Yair** and **Or Safran**, with special thanks to **Omer Agmon**.

Fork maintained by **Muhammad Hassan**. The new branding and viewer roadmap belong to pipe-a-boo.

[MIT license](LICENSE.md) · Copyright (c) 2016 OmerYa. Original notices remain in [Luigi](Luigi/LICENSE), [Mario](Mario/LICENSE) and [EasyHook](Mario/EasyHook.LICENSE).
