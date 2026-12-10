VeilScout
===================
[![GitHub release (with filter)](https://img.shields.io/github/v/release/kalcryp/VeilScout?style=for-the-badge&labelColor=1E2126&color=0C637F)](https://github.com/kalcryp/VeilScout/releases)
[![GitHub all releases downloads](https://img.shields.io/github/downloads/kalcryp/VeilScout/total?style=for-the-badge&labelColor=1E2126&color=EF476F)](https://github.com/kalcryp/VeilScout/releases)
[![Build + Tests Workflow Status (with event)](https://img.shields.io/github/actions/workflow/status/kalcryp/VeilScout/pr-build-and-unit-tests.yml?style=for-the-badge&label=%F0%9F%9B%A0%EF%B8%8F%20Build%20%2B%20Unit%20tests&labelColor=1E2126&color=09C3A5)](https://github.com/kalcryp/VeilScout/actions/workflows/pr-build-and-unit-tests.yml)

Fork de AlbionOnline-StatisticsAnalysis adaptado para VeilScout: loot logger de World Boss, comparador de depósitos y sesiones contra el servidor wb-loot-api.

A tool to easily read auction house data with a loot logger, damage meter, dungeon tracker, dungeon entry timer, crafting calculator, map history and player information

<p align="center" align='right'>
  <img src="https://user-images.githubusercontent.com/14247773/147143464-c36d0cba-dddb-4b34-bd2e-11e3f65e3289.png" data-canonical-src="https://user-images.githubusercontent.com/14247773/147143464-c36d0cba-dddb-4b34-bd2e-11e3f65e3289.png" width="400" height="400" />
</p>

## Getting Started

### Prerequisites & Installation
- You need **Windows 10** or higher
- Install **.NET 10.0 Desktop Runtime** (v10.0.0 or higher) [here](https://dotnet.microsoft.com/en-us/download/dotnet/10.0) (To start the tool)

**Download the VeilScout**
[**DOWNLOAD**](https://github.com/kalcryp/VeilScout/releases/latest)
Unzip the `.zip` file and start `VeilScout.exe` with a double click. You may not be able to see the `.exe`. Don't worry, usually it's the file with the icon.  
[Latest release](https://github.com/kalcryp/VeilScout/releases/latest)

![tool_dir](https://user-images.githubusercontent.com/14247773/170473306-4dcc629e-384e-41b2-ada8-657cabe1b472.png)


### Tracking via socket
If tracking is used via socket, the tool only needs to be started as an administrator for it to work fully.

### Tracking via Npcap
As an alternative there is the Npcap variant, for this Npcap must be installed, but the tool must no longer be started as administrator.
In addition, a filtering is available for VPN users that allows IP and port filtering.

https://npcap.com/ (Normally the latest version should work!)

## Is This Allowed
[Debate](https://forum.albiononline.com/index.php/Thread/124819-Regarding-3rd-Party-Software-and-Network-Traffic-aka-do-not-cheat-Update-16-45-U/) (Original link),  [Clarified](https://forum.albiononline.com/index.php/Thread/153238-DPS-METER/#:~:text=As%20noted%20on%20the%20GitHub,to%20use%20it%20without%20concern.) (2023 short CM answer)  

✅ Only monitors

✅ Does not modify our game client

✅ Does not track players that are not within the player's view

✅ Does not have an overlay to the game

## FAQ
### Which operating system is supported?
✅ Windows 10 and later

❌ Windows XP, Vista, 7 and 8 are not supported!

❌ Linux is currently not supported!

❌ Mac is currently not supported!

### Can I use the tool with Geforce Now
No, unfortunately this is not technically possible.

### Can I use the tool with ExitLag or VPN?
Yes, VPN or ExitLag can generally be used, if you use Npcap tracking

### How fast does my internet need to be?
An internet connection with at least 1M/bit (256KB/s) download rate.

### Can I use the tool even if the game is not started
Yes, but not all features are available. 
It is only important that you set the game server from automatic to one of your choice in the settings. Otherwise the tool does not know for which server it should load data.

## WIKI
More information can be found on the [Wiki](https://github.com/kalcryp/VeilScout/wiki) pages.

## Credits
VeilScout es un fork de [AlbionOnline-StatisticsAnalysis](https://github.com/Triky313/AlbionOnline-StatisticsAnalysis), creado originalmente por Triky313 y sus contribuidores.

## Contributors
<!-- readme: contributors -start -->
<table>
<tr>
    <td align="center">
        <a href="https://github.com/Triky313">
            <img src="https://avatars.githubusercontent.com/u/14247773?v=4" width="50;" alt="Triky313"/>
            <br />
            <sub><b>Aaron Schultz</b></sub>
        </a>
    </td>
    <td align="center">
        <a href="https://github.com/arabinos">
            <img src="https://avatars.githubusercontent.com/u/115917138?v=4" width="50;" alt="arabinos"/>
            <br />
            <sub><b>Marcin Wieczorek</b></sub>
        </a>
    </td>
    <td align="center">
        <a href="https://github.com/bluenyx">
            <img src="https://avatars.githubusercontent.com/u/96876?v=4" width="50;" alt="bluenyx"/>
            <br />
            <sub><b>SeoheeKhang</b></sub>
        </a>
    </td>
    <td align="center">
        <a href="https://github.com/isnullibi">
            <img src="https://avatars.githubusercontent.com/u/100205074?v=4" width="50;" alt="isnullibi"/>
            <br />
            <sub><b>Null</b></sub>
        </a>
    </td>
    <td align="center">
        <a href="https://github.com/ewersonmssilva">
            <img src="https://avatars.githubusercontent.com/u/26557729?v=4" width="50;" alt="ewersonmssilva"/>
            <br />
            <sub><b>Ewerson</b></sub>
        </a>
    </td>
    <td align="center">
        <a href="https://github.com/NuberuSH">
            <img src="https://avatars.githubusercontent.com/u/45773746?v=4" width="50;" alt="NuberuSH"/>
            <br />
            <sub><b>Dani Tallón</b></sub>
        </a>
    </td></tr>
<tr>
    <td align="center">
        <a href="https://github.com/kkkingim">
            <img src="https://avatars.githubusercontent.com/u/22095496?v=4" width="50;" alt="kkkingim"/>
            <br />
            <sub><b>Vagitus</b></sub>
        </a>
    </td>
    <td align="center">
        <a href="https://github.com/Faeeth">
            <img src="https://avatars.githubusercontent.com/u/37340968?v=4" width="50;" alt="Faeeth"/>
            <br />
            <sub><b>Faeeth</b></sub>
        </a>
    </td>
    <td align="center">
        <a href="https://github.com/Me1onSeed">
            <img src="https://avatars.githubusercontent.com/u/81557800?v=4" width="50;" alt="Me1onSeed"/>
            <br />
            <sub><b>瓜子</b></sub>
        </a>
    </td>
    <td align="center">
        <a href="https://github.com/PurpleGale">
            <img src="https://avatars.githubusercontent.com/u/90148755?v=4" width="50;" alt="PurpleGale"/>
            <br />
            <sub><b>Null</b></sub>
        </a>
    </td>
    <td align="center">
        <a href="https://github.com/taco0603">
            <img src="https://avatars.githubusercontent.com/u/19679024?v=4" width="50;" alt="taco0603"/>
            <br />
            <sub><b>Null</b></sub>
        </a>
    </td>
    <td align="center">
        <a href="https://github.com/1027603857">
            <img src="https://avatars.githubusercontent.com/u/38471268?v=4" width="50;" alt="1027603857"/>
            <br />
            <sub><b>Null</b></sub>
        </a>
    </td></tr>
<tr>
    <td align="center">
        <a href="https://github.com/acelan">
            <img src="https://avatars.githubusercontent.com/u/71646?v=4" width="50;" alt="acelan"/>
            <br />
            <sub><b>AceLan Kao</b></sub>
        </a>
    </td>
    <td align="center">
        <a href="https://github.com/ivanmaxlogiudice">
            <img src="https://avatars.githubusercontent.com/u/3275920?v=4" width="50;" alt="ivanmaxlogiudice"/>
            <br />
            <sub><b>Iván Máximiliano, Lo Giudice</b></sub>
        </a>
    </td>
    <td align="center">
        <a href="https://github.com/devsurimlee">
            <img src="https://avatars.githubusercontent.com/u/53467957?v=4" width="50;" alt="devsurimlee"/>
            <br />
            <sub><b>Surim Lee</b></sub>
        </a>
    </td>
    <td align="center">
        <a href="https://github.com/lx78WyY0J5">
            <img src="https://avatars.githubusercontent.com/u/84735589?v=4" width="50;" alt="lx78WyY0J5"/>
            <br />
            <sub><b>Null</b></sub>
        </a>
    </td>
    <td align="center">
        <a href="https://github.com/rdayltx">
            <img src="https://avatars.githubusercontent.com/u/82792422?v=4" width="50;" alt="rdayltx"/>
            <br />
            <sub><b>DayLight</b></sub>
        </a>
    </td>
    <td align="center">
        <a href="https://github.com/zenion">
            <img src="https://avatars.githubusercontent.com/u/4081449?v=4" width="50;" alt="zenion"/>
            <br />
            <sub><b>Josh Stout</b></sub>
        </a>
    </td></tr>
<tr>
    <td align="center">
        <a href="https://github.com/Kukkimonsuta">
            <img src="https://avatars.githubusercontent.com/u/737093?v=4" width="50;" alt="Kukkimonsuta"/>
            <br />
            <sub><b>Lukáš Novotný</b></sub>
        </a>
    </td>
    <td align="center">
        <a href="https://github.com/Dibort">
            <img src="https://avatars.githubusercontent.com/u/7732931?v=4" width="50;" alt="Dibort"/>
            <br />
            <sub><b>Null</b></sub>
        </a>
    </td>
    <td align="center">
        <a href="https://github.com/dyj0816">
            <img src="https://avatars.githubusercontent.com/u/40786887?v=4" width="50;" alt="dyj0816"/>
            <br />
            <sub><b>Redmeier</b></sub>
        </a>
    </td>
    <td align="center">
        <a href="https://github.com/mleen4">
            <img src="https://avatars.githubusercontent.com/u/63968148?v=4" width="50;" alt="mleen4"/>
            <br />
            <sub><b>Michael</b></sub>
        </a>
    </td></tr>
</table>
<!-- readme: contributors -end -->
