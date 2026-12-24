# OpenTaan DataSub Editor

A desktop editor (Windows, macOS, Linux) for the ten tables in the TAAN client's `DataSub` folder. It decrypts them in memory, lets you edit them, and writes them back in the format the client reads.

It looks and works like [OpenTaan Server Switcher](https://github.com/ILPAL/opentaan-server-switcher). The file format comes from the OpenTaan server's DataSub code and from the client itself.

| File | Table | What it holds |
| --- | --- | --- |
| `data00.0m` | Items | Names, descriptions, options and costume pieces |
| `data01.0m` | Shop | Stocks, their rows, and prices |
| `data02.0m` | Texts | The client's messages, by key |
| `data03.0m` | Banned words | What chat masks and names may not have |
| `data04.0m` | Colours | The colours items come in |
| `data05.0m` | Weapons | Damage, blast size, angles, energy, sounds |
| `data06.0m` | Game items | Items used in a match, and how likely each drops |
| `data07.0m` | Maps | The maps, and which channel modes can pick them |
| `data08.0m` | Item options | What options are called, and their ranges |
| `data09.0m` | Bingo cards | Cells, materials and rewards |

**This repository has no game files and must never get any.** `.gitignore` leaves out `*.0m`, but an exported XML is the client's data too, so keep it outside the repository.

## Run it

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download).

```sh
dotnet run --project src/OpenTaan.DataSubEditor.Editor
```

You can give it a folder or a file: `dotnet run --project src/OpenTaan.DataSubEditor.Editor -- "/path/to/DataSub"`.

## Use it

Open the client's `DataSub` folder. Every table opens at once, so a number can show what it names: a shop row says `579 · Phong cách…` and not only `579`.

- **Tree** shows the records as they are nested. **Table** shows all records of one kind, one to a row. **Raw XML** is what an export writes. **Changes** lists every edit since the last save, each with its own Revert.
- In the table, click a record to select it and click again to edit a cell. Enter goes to the cell below, Tab to the next one, and Escape drops the edit. Click a header to sort; this does not change the order in the file.
- The panel on the right has every value of the selected record. The magnifier picks an item, colour or card by name, and the link under a value opens what it names.
- Search in the table also finds names: `ring` finds the shop rows that sell a ring.
- A field called `Field 1E (unused)` is one the client loads and saves but never uses, so nothing tells what it was for. The number is its offset in the client's own record.

| Keys (Cmd on macOS) | |
| --- | --- |
| Ctrl+S, Ctrl+Shift+S | Save this table, save all |
| Ctrl+Z, Ctrl+Shift+Z | Undo, redo (each table has its own history) |
| Ctrl+F, Ctrl+H | Find, replace |
| Ctrl+D, Delete | Duplicate, delete the selected record |
| Ctrl+1 to Ctrl+4 | Tree, Table, Raw XML, Changes |

### After you save

The OpenTaan server reads its own copy of four tables: items, shop, game items and bingo cards. **When you change one of them, put it in the server's `client-data` folder too**, and restart the server and the client. Otherwise the client shows one price and the server takes another. The editor reminds you on these four. The other six are read by the client only.

## What keeps your files safe

- A save uses the key and flags the file already had. The key is stored in each file, so there is none to set.
- The first save keeps the file it replaces as `.bak`. Later saves never replace that backup.
- Before anything is written, the new file is decrypted and read again and must give the same records. It is written beside the old one and then moved into place.
- A value that does not fit its field, or an id used twice, blocks the save. Things that are only suspicious are warnings, such as a shop row for an item that does not exist, or a text that lost a `%d` the client fills in.

## Command line

```sh
dotnet run --project src/OpenTaan.DataSubEditor.Cli -- info     DataSub
dotnet run --project src/OpenTaan.DataSubEditor.Cli -- validate DataSub
dotnet run --project src/OpenTaan.DataSubEditor.Cli -- export   DataSub/data01.0m shop.xml
dotnet run --project src/OpenTaan.DataSubEditor.Cli -- import   shop.xml DataSub/data01.0m --force
```

For the item, shop, game item and bingo tables this is the same XML as the OpenTaan server's `convert` command, so a file from one can be read by the other.

## The format

All numbers are little-endian.

| Part | |
| --- | --- |
| `u32` | Size of the file, less 4 |
| `u8` | `S` |
| `u8` | Flags: 1 = compressed with zlib, 2 = scrambled |
| `u32` | Adler-32 of the records, started from 0 and not 1 |
| `u32` | Key, when scrambled |
| `u32` | Size of the records, when compressed |
| | The records, compressed and then scrambled |

The records are scrambled by XOR with 16 words, over and over. The first is the key XOR `0x8473FBC1`, and each next one is `0x7B8C043F` less. The client's own files all use the key `0xA3B473C3` and both flags.

A text is a `u32` count of UTF-16 units and then the units. A list is a `u32` count and then its records. An object starts with `47AA`, the id of its class (the same sum, of the class name) and a `u16` number; `47BB` and a number stand for an object that came before. `src/OpenTaan.DataSubEditor.Core/Schema/Tables` has every field of every table.

## Projects

| Folder | |
| --- | --- |
| `src/OpenTaan.DataSubEditor.Core` | The format, the tables, editing, checks and XML. No user interface |
| `src/OpenTaan.DataSubEditor.Editor` | The editor, with [Avalonia](https://avaloniaui.net) |
| `src/OpenTaan.DataSubEditor.Cli` | The command line tool |
| `tests/OpenTaan.DataSubEditor.Core.Tests` | Tests, with invented tables only |

```sh
dotnet test
OPENTAAN_DATASUB="/path/to/DataSub" dotnet test   # also checks that the client's own files are written back exactly
```

## License

GPL-3.0. See [LICENSE](LICENSE).
