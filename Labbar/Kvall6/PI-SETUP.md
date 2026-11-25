# Raspberry Pi: Flasher som tjänst

Pi:n lyssnar på subscriptionen `lamp` på topicen `build-events` och styr en GPIO-utgång. Misslyckat bygge slår på utgången (saftblandaren), lyckat bygge slår av den.

## 1. Koppling

- Utgång: **GPIO 26** (BCM), fysisk pinne **37**. Jord på pinne **39**, precis bredvid.
- Koppla **aldrig** blandaren direkt till GPIO. Använd en relämodul eller solid-state-relä som är dimensionerat för blandaren, och låt behörig person göra allt som rör nätspänning.
- Många relämoduler slår till när pinnen är **låg** (active-low). Sätt då `Flasher__ActiveLow=true` i `/etc/flasher.env`. Tjänsten startar och stängs ned i läget "av" för båda varianterna.
- Testa hårdvaran innan tjänsten startas (Raspberry Pi OS Bookworm):

```bash
pinctrl set 26 op dh    # hög
pinctrl set 26 op dl    # låg
```

## 2. Operativsystem och .NET 10

Raspberry Pi OS **64-bit** (Lite räcker), SSH påslaget. Kontrollera version och arkitektur:

```bash
cat /etc/os-release   # Debian 13 (trixie) eller 12 (bookworm)
uname -m              # aarch64 = 64-bit. armv7l = 32-bit, då gäller "Alternativ" nedan
```

Microsofts paketflöde har .NET 10 för **Arm64** (inte 32-bitars Arm). Debian 13:

```bash
wget https://packages.microsoft.com/config/debian/13/packages-microsoft-prod.deb -O packages-microsoft-prod.deb
sudo dpkg -i packages-microsoft-prod.deb
rm packages-microsoft-prod.deb
sudo apt-get update
sudo apt-get install -y dotnet-runtime-10.0
dotnet --list-runtimes
```

Debian 12: samma kommandon, men byt `13` mot `12` i adressen. Flasher behöver bara basruntime, inte ASP.NET Core.

`apt` lägger `dotnet` i `/usr/bin/dotnet`, vilket är det `flasher.service` använder.

**Alternativ (32-bitars OS eller utan apt):** installera med skriptet till `/opt/microsoft/dotnet`, publicera med `-r linux-arm` och ändra `ExecStart` i `flasher.service` till `/opt/microsoft/dotnet/dotnet`.

```bash
curl -sSL https://dot.net/v1/dotnet-install.sh -o dotnet-install.sh
chmod +x dotnet-install.sh
sudo ./dotnet-install.sh --runtime dotnet --channel 10.0 --install-dir /opt/microsoft/dotnet
```

Användaren i `flasher.service` är `pi`. Heter din användare något annat, ändra `User` och `Group`. Kontrollera också att klockan stämmer (SAS-token avvisas vid stor tidsskillnad): `timedatectl`.

## 3. Publicera och kopiera över

På utvecklingsdatorn, i `Kvall6`:

```powershell
dotnet publish Flasher -c Release -r linux-arm64 --no-self-contained -o publish/flasher
scp -r publish/flasher/* pi@raspberrypi.local:/apps/flasher/
```

Skapa mappen först på Pi:n:

```bash
sudo mkdir -p /apps/flasher
sudo chown pi:pi /apps/flasher
```

## 4. Hemligheten

Kör `03-pi-connection.ps1` på utvecklingsdatorn. Den lägger tre rader i urklipp: `ServiceBus__ConnectionString` (Listen-policyn på topicen), `ServiceBus__Topic` och `ServiceBus__Subscription`. På Pi:n:

```bash
sudo nano /etc/flasher.env
```

Klistra in raderna. Lägg vid behov till:

```
ServiceBus__UseWebSockets=true
Flasher__ActiveLow=true
Flasher__GpioPin=26
```

```bash
sudo chmod 600 /etc/flasher.env
```

Använd Listen-policyn, inte root-nyckeln. Pi:n ska bara kunna läsa.

## 5. Installera tjänsten

```bash
sudo cp /apps/flasher/flasher.service /etc/systemd/system/
sudo systemctl daemon-reload
sudo systemctl enable --now flasher.service
systemctl status flasher.service
journalctl -u flasher.service -f
```

Loggen ska säga `Lyssnar på build-events/Subscriptions/lamp.` Starta om efter nya publiceringar: `sudo systemctl restart flasher.service`.

## 6. Prova

På utvecklingsdatorn: `./04-test.ps1 -Result failed` tänder utgången, `./04-test.ps1 -Result succeeded` släcker den. Loggen på Pi:n visar `Hanterade bygge ...`.

## Felsökning

| Symptom | Orsak och åtgärd |
|---|---|
| `Error setting pin mode` eller liknande på Raspberry Pi 5 | Pinnarna ligger på RP1-chippet. Kör `gpiodetect`, hitta raden med `pinctrl-rp1` och sätt `Flasher__GpioChip=<numret>` i `/etc/flasher.env` (4 på bookworm, ofta 0 på trixie). Behöver libgpiod: `sudo apt install gpiod`. |
| `Permission denied` mot GPIO | `groups pi` ska innehålla `gpio`. Annars `sudo usermod -aG gpio pi` och starta om tjänsten. |
| `Pin 26 is already open` | Ett annat program (till exempel gamla TestGPIO) håller pinnen. Stoppa det. |
| Tjänsten startar om hela tiden | `journalctl -u flasher.service -n 50`. Vanligast: `ServiceBus:ConnectionString` saknas (valideringen stoppar start) eller runtime saknas. |
| Inga meddelanden kommer fram | Port 5671 blockeras. Sätt `ServiceBus__UseWebSockets=true` (port 443). |
| Auktoriseringsfel | Fel policy eller fel klocka på Pi:n. |
| Utgången är på vid start | Relämodulen är active-low. Sätt `Flasher__ActiveLow=true`. |
| Utgången är av efter omstart trots trasigt bygge | Förväntat. Tjänsten startar alltid i läget "av" och tänder först vid nästa meddelande. |
