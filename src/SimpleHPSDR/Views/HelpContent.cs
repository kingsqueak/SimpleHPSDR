namespace SimpleHPSDR.Views;

/// <summary>
/// The Help window's text. In a topic's body, "## " starts a subheading,
/// "- " a bullet, and a blank line a new paragraph.
/// </summary>
public static class HelpContent
{
    public static readonly (string Title, string Body)[] Topics =
    [
        ("Getting started", """
SimpleHPSDR runs an OpenHPSDR radio from your computer. The radio connects over your network; the app shows the band and holds the controls, and an engine inside the app does the signal processing. It can also receive with an SDRplay or RTL-SDR receiver on USB, alone or as the panadapter for a conventional transceiver.

## First start
The very first start takes around 8 minutes or more while the signal processing is tuned to your computer. A window shows progress. Leave the app open until it finishes. This only happens again after some updates. A Raspberry Pi skips this: its package brings the tuning ready-made.

## Band plan
Choose the plan for your region or licence class, or General Coverage for no restrictions. You can change it later in Config > Station, where you also choose whether going outside the plan warns you or blocks transmit.

The strip along the top of the spectrum follows the plan: green where it lets you transmit, red where it keeps the band for another licence class, and grey for broadcast bands, CB and WWV. White lines mark the edges. Turn it off, or make its colours fainter, in Config > Station > Band plan.

## Choosing your radio
The radio picker opens next. Pick your radio and press Connect. Several radios report the same ID, so choose yours under Radio model if asked: it sets the S-meter calibration and the power amplifier and PureSignal defaults. Tick "Connect to this radio automatically next time" to skip this.

Brick SDRs (Brick2 and Brick3) are recognised and named in the list.

An SDRplay RSP or an RTL-SDR dongle plugged into this computer is listed too, as a receiver on USB. It receives only; see "USB receivers and your own rig".

If no radio appears, check that it's on and on the same network, or type its address under "Or by address". Network help lists what a firewall has to allow.

To give the radio a fixed address of its own, or put it back on DHCP, select it and press Network… (see "The radio's network address" under Troubleshooting).

## Finding your way around
- Top row: band, mode and memories, the frequency, and the meters.
- Second row: the filters, then everything that shapes what you hear (RFG, AGC, NB, NR, ANF, SQL, RX Lev), and a close-up of the signal.
- Middle: the band strip, the panadapter and the waterfall.
- Under the panadapter: its display controls on the left; the antenna, the radio's name, Config and the view button on the right.
- Bottom row: volume, transmit, the voice keyer and the clock.
- The view button, at the right end of the line under the panadapter, changes the arrangement: controls above and below the panadapter, then all the controls in a panel at its side (the panadapter gets the window's full height), then the small window. Right-click it to pick one; the menu also has the touch layout, with large buttons, whose own view button (beside ☰) brings this one back, and the retro layout, a drawn front panel (see Retro front panel). Your choice is remembered. With the panel at the side, drag the bar between it and the panadapter to set the panel's width, or double-click the bar for the usual width. In a window too narrow for that width the panel gives way, and comes back when the window is wide again.
- The Tools menu has the antenna analyser, the signal analyser and the wideband view; the Help menu has this window, update checks and About SimpleHPSDR (on a Mac, About is in the SimpleHPSDR menu).
- When a newer version is out, a note under the status line says so. Click it to open the Releases page (nothing is downloaded or installed by the app), or click its ✕ to hide it until the next version.

## The most useful tip
A small mark in a button's bottom right corner means it has more behind a right-click. A ▾ means a click opens a list or a popup. Hover over anything for a short explanation. Blue means a control is on.
"""),

        ("Shortwave listening", """
## DRM
Where the DRM decoder is installed, the Mode menu has DRM. It needs the TCI server on, in Config > CAT & TCI. Choosing it opens a list of DRM broadcasts: click one to tune it, or tune by hand. DRM stations are listed by the centre of their channel. CTUN turns off while DRM is on and comes back afterwards.

While DRM is on, a DRM button appears beside the filters, and a box at the bottom of the waterfall shows the station, how the signal is doing and any text message it sends. Mute and AF work as usual. Click the button to open the list again. Right-click it to pick another service on stations that carry more than one, or to turn DRM off. DRM is receive only.

## The station guide (SWL)
Choose SWL from the Mode menu. The radio defaults to SAM, with a 10 kHz broadcast filter if SAM has no saved settings on that band, and the station guide opens. SAM is only the starting point: change the mode or filter as you like and SWL stays on.

While SWL is on, an SWL button appears beside the filters. Click it to open the guide; you can close the guide at any time and SWL carries on. Right-click the button to turn SWL off.

The guide lists non-digital stations from the EiBi shortwave schedule (eibispace.de), from long wave up, in your local time. It updates itself and works from its saved copy when you're offline. Click a heading to sort, pick a language, or search. Click a station to tune it; your mode doesn't change.

While SWL is on, a box at the bottom of the waterfall shows the station EiBi lists on your tuned frequency, within 1 kHz: its name, language, target area, site and end time. Any others sharing the frequency are named under it. This works however you tune, not only from the guide, and the box goes away when nothing is listed there.

The box and the guide show what's scheduled, not what's identified from the signal, so what you're hearing may be a different station. Voice utility stations in the list usually need USB rather than SAM.
"""),

        ("USB receivers and your own rig", """
SimpleHPSDR can also run from a receiver on a USB port: an SDRplay RSP or an RTL-SDR dongle. These receive only. On their own they make SimpleHPSDR a general receiver. Beside a conventional transceiver they give it a panadapter: the receiver shows the band, the rig transmits, and the two tune together (see "Beside a transceiver" below).

## What you need
- SDRplay RSP (RSP1, RSP1A, RSP1B, RSP2, RSPduo, RSPdx and the like): nothing to install on a Mac or on Linux, where simplersp, an optimized driver that comes with SimpleHPSDR, is used. On Windows install SDRplay's API, version 3.15 or later, from sdrplay.com/api; it isn't part of SimpleHPSDR. Only one program at a time can use a receiver, so close SDRuno, SDRconnect or anything else using it. On Linux, plug the RSP in again after installing SimpleHPSDR.
- RSP driver, in the radio picker, chooses between simplersp and the SDRplay API, for every RSP. The change takes effect at once and is remembered. The S-meter can read differently with each. On Windows simplersp needs the WinUSB driver for the RSP, set with Zadig, and the SDRplay API can't use the RSP while it has that driver; this has not been tried.
- RTL-SDR dongle: nothing to install on a Mac or on Windows; the library comes with SimpleHPSDR. On Windows the dongle needs the WinUSB driver, set once with Zadig, as for any RTL-SDR program. On Linux install your distribution's librtlsdr package (librtlsdr2 or librtlsdr0 on Debian, Ubuntu and Raspberry Pi OS, rtl-sdr on Fedora and Arch). The package brings the rule that lets you open the dongle without being root; unplug the dongle and plug it back in after installing. If it is still refused, the kernel's TV driver (dvb_usb_rtl28xxu) has taken it: blacklist that driver, as the RTL-SDR guides for your distribution describe. Debian 12's librtlsdr0 is too old to know the RTL-SDR Blog V4.
- An RTL-SDR on another computer: run rtl_tcp there (rtl_tcp -a that-computer's-address). In the radio picker, type the address, tick rtl_tcp beside the address box and connect. Port 1234 is used when you leave it out. The server is listed from then on, marked "on the network"; Forget takes it off the list with its saved settings.

Developed and tested with an RSPdx, an RSP1 and a Nooelec NESDR SMArt v5. Other RSP models, the RTL-SDR Blog V3 and V4, and Windows and Linux are new ground: reports are welcome.

## Connecting
Open the radio picker (click the radio's name, or Radio… in the touch drawer). Receivers on USB are listed with the network radios, named with "receive only". Pick one and press Connect. A receiver with more than one antenna socket asks which your feed is on; that is remembered for each receiver. Take over, Firmware… and Network… don't apply to a USB receiver.

If the list is empty, the picker says what a USB receiver needs: SDRplay's API when that is the RSP driver, or on Linux the librtlsdr package. It also warns when the RSP driver isn't answering. If it says another program has the receiver open, close it there and press Search again.

If the receiver is unplugged while in use, SimpleHPSDR waits a few seconds for it to come back, then disconnects and shows a banner. Plug it in and choose it again.

## What's different with a receiver
- The transmit controls are hidden, in every layout: MOX, TUNE, VOX, PS, Mon, the TX levels, Amp, the voice keyer and the power, SWR and ALC meters. REC stays.
- Span offers 192, 384, 768 and 1536 kHz.
- The dial goes as high as the receiver does: 2 GHz on an RSP, 1766 MHz on an RTL-SDR. The Band menu gets 2 m, 1.25 m, 70 cm, 33 cm and 23 cm. Anywhere else, type the frequency with a decimal point: 162.4 or 446.0 is MHz, while 1010 is still kHz. FM is narrow, for two-way radio and weather stations; broadcast stations on FM sound distorted.
- On disconnecting above 60 MHz the dial goes back to where it last was on HF.
- With a rig link, the receiver goes only where your rig can follow: if the rig refuses a frequency, the dial returns to the rig's. Turn the link off to listen on VHF.
- A transverter band in Config > Station works ahead of a receiver too. Outside its range the receiver is tuned directly.
- RFG and the Ant button give way to an RF button, which shows the receiver's total gain, with an OVL light beside it. In the touch layout the same controls are at the top of Front end in the ☰ drawer. On the retro panel the ATT switch steps the gain.
- RX2 works, inside RX1's span: it listens to the same stretch of band the receiver is already taking in. There is no A2 or B2.
- The wideband view and diversity need an OpenHPSDR radio.
- The S-meter allows for the receiver's gain, so it holds still when the gain changes. It is set to read close to a typical transceiver's meter, not to a laboratory standard; Config > Calibration trims it.

## The RF button: SDRplay
- Antenna: the socket your feed is on.
- LNA: the front end's gain step. Left is the most gain. Auto LNA turns it down when the receiver overloads and back up when it can; the slider is then the most gain it may use.
- IF gain, and Auto IF: Auto IF follows the level of the band, slowly, so static crashes don't move it. The noise floor on the display moves when it changes the gain; turn Auto IF off to hold the floor still and set IF gain yourself.
- MW/FM notch: the receiver's filters for the AM and FM broadcast bands, for a strong local station.
- HDR (an RSPdx or RSPdx-R2 with the simplersp driver): below 2 MHz the antenna goes past the tuner straight to a converter, which copes better with strong medium wave and longwave signals. It is on unless you switch it off, and changes nothing above 2 MHz. Tuning across 2 MHz, or switching it below 2 MHz, restarts the stream: a brief gap. The LNA then has its own 22 steps of 3 dB, and the S-meter can read some dB differently from the tuner's.
- HDR width: how much HDR mode passes around the centre of the display. "Follows the span" picks the narrowest that covers it. With a narrow one centred low (centre plus half the width not over 500 kHz) the receiver also keeps medium wave off the converter, for longwave listening.
- Zero IF: an alternative to the usual low IF. Low IF has no spike in the middle of the display. Changing it restarts the receiver, with a second or two of silence.
- Ppm: corrects the receiver's frequency error. Zero-beat a standard such as WWV and adjust.
- Bias T: puts DC on the coax for a masthead preamp. The panel names the socket it feeds. Never turn it on with anything but such a preamp on that socket: DC into a rig's output, a splitter or a grounded antenna can do damage. It is locked off while a rig link is set up.
- OVL lights while the receiver's converter is overloaded. Use less gain, or leave Auto LNA on.

## The RF button: RTL-SDR
- Gain: the tuner's gain step, shown in dB. Left is the most gain. With Auto gain on, the gain is cut at once when the dongle overloads, is kept down for half a minute, and otherwise follows the band slowly; the slider is the most it may use.
- Below 24 MHz, a dongle without an upconverter (the RTL-SDR Blog V3, Nooelec's and most others) receives by direct sampling on its Q branch. The panel says so. There is no gain control in that mode, and no filtering in the dongle: a strong local AM broadcast station can overload it, and a band-pass or broadcast-reject filter in the feed is the cure. Sensitivity is modest; on the lower HF bands with a full-size antenna it does well.
- An RTL-SDR Blog V4 has an upconverter for HF and keeps its gain control there.
- Ppm, and Bias T on dongles that have it (the same warning applies).
- The dongle always runs at 1536 kHz; narrower spans are made from that in software.

## Beside a transceiver
A receiver and a rig need to share the antenna, and the receiver must never see the rig's transmit power. Ways that work:
- The rig's own receive output. Many rigs have one meant for exactly this: an RX antenna out, a panadapter or IF output, or a drive output switched to receive-only use (the TS-590's DRV connector, for one). The rig disconnects it on transmit.
- A transmit/receive switch made for SDRs (such as an MFJ-1708 type), which grounds the receiver's feed whenever the rig is keyed.
- A separate receive antenna, well away from the transmit antenna. With high power or close antennas the receiver still needs protecting.
Never put a receiver on a plain T-piece or splitter with a transmitter. A few watts will destroy its front end.

## The rig link
Config > Rig connects SimpleHPSDR to the rig, so the two stay on the same frequency and mode. Tick Rig link and choose the kind:
- Kenwood (serial CAT): the rig's USB or COM port and its speed, which must match the rig's menu (TS-590SG menu 68, TS-590S menu 62). Assert RTS is on to start with, as a TS-590 sends nothing without it; turn it off only if your rig's menus use RTS for PTT.
- TCI server: for a rig run by a program with a TCI server, such as 590Ctrl, or an SDR transceiver's own. Give the host and port. 590Ctrl and SimpleHPSDR's own TCI server both default to port 40001, so on one computer move one of them.
- Hamlib: any rig (rigctld, started here): for Icom, Yaesu, Elecraft and every other rig Hamlib knows. Type to search the model list, then give the serial port and speed. Options takes extra Hamlib settings such as civaddr=0x94 for an Icom. SimpleHPSDR starts rigctld only while the link is in use and stops it afterwards. Hamlib itself isn't included: brew install hamlib on a Mac, the libhamlib-utils package on Debian, Ubuntu and Raspberry Pi OS (hamlib on Fedora and Arch), or Hamlib's Windows download. The page says which Hamlib it found; Look again searches after you install it.
- rigctld already running: the host and port (4532) of a rigctld you run yourself, on this or another computer.
- flrig: the host and port (12345) of a running flrig. Start the rig's connection in flrig first.

Only one program can have a rig's serial port. Close any other program using it, or reach the rig through that program (TCI, rigctld or flrig).

The link runs only while a USB receiver is connected. With an OpenHPSDR radio the port is left alone, so your usual rig program can have it. The line near the bottom of the page shows the state: connected, with the rig's model, frequency and mode; or not answering, switched off, or what is wrong with the port. A lost link comes back by itself.

## Tuning with a rig link
- Tune in the app (click the display, the wheel, typing, band and mode buttons) and the rig follows. The two ticks under Follow on the Rig page turn each direction off.
- Turn the rig's knob, or change band or mode at the rig, and the app follows. The display stands still and the dial line moves across it, as with CTUN on. The VFO lock doesn't stop the rig's knob.
- When the link starts, the app goes to where the rig is.
- The rig's data modes (USB-DATA, FSK and the like) are DIGU and DIGL here. SAM here leaves the rig in AM.
- CW offset is for a rig whose CW dial sits a pitch away from the app's. Most agree as they are: leave it at 0 unless the same signal reads differently on the two.
- RIT at the rig isn't followed, and a rig on a memory channel can't be tuned from the app.
- In split, the app stays on the rig's receive frequency.

## When the rig transmits
The app knows when the rig is keyed, however you key it. While it transmits, the receiver's audio is muted (untick "Mute the receiver while the rig transmits" to hear it), its automatic gain is held so it isn't left deaf afterwards, and RIG TRANSMITTING shows at the top of the panadapter. Nothing is sent to the rig during an over; tuning you do in the app meanwhile is sent when it ends. Programs using the audio from SimpleHPSDR's TCI server still get it during an over.

## Keying the rig from here
As it comes, SimpleHPSDR never keys the rig. To allow it, tick "Key the rig from here" under Transmit on the Rig page, with an antenna or dummy load on the rig. Then:
- Once the rig is connected and answering, MOX appears in its usual place. It puts the rig in transmit and takes it out again. In SSB the rig's microphone is live; with the rig in a data mode its USB or rear audio input is used. In CW it only puts the rig in transmit: the carrier is the rig's own key or keyer.
- Programs using SimpleHPSDR's CAT or TCI server (WSJT-X, fldigi, a logger) can key the rig through it.
- TUNE, VOX, the voice keyer and PureSignal stay hidden, and the recorder and the CW window can't key the rig. No audio or CW goes from SimpleHPSDR to the rig; a digital program plays to the rig's own sound device.
- The time-out, 10 to 600 seconds, ends an over that runs too long. The over also ends if the rig stops answering, the receiver is disconnected, a Rig setting changes or the app closes.
- Set the rig's own time-out timer as well. If this computer or the app stops dead while the rig is keyed over a serial link, nothing is left to unkey it but the rig.
"""),

        ("Coming from a traditional radio", """
Nearly everything on a front panel is here under a different name. This is where to find the controls you know. If you would rather have the front panel itself, the retro layout draws one, with knobs and keys (see Retro front panel).

- VFO knob: the mouse wheel over the frequency or the panadapter. Step sets the size of each click.
- Keypad frequency entry: click the frequency and type.
- Band scope: the panadapter. The waterfall below it is the same picture over time.
- AF gain: the AF slider.
- RF gain: the Threshold slider on AGC's right-click, which sets where AGC starts working.
- Preamp and attenuator: RFG.
- IF width or filter: the filter buttons, or drag the edges in the close-up.
- Noise blanker: NB. Noise reduction: NR. Notch: ANF, with manual notches on its right-click.
- CW audio peak filter: APF, shown in CW, with width, gain and tune on its right-click.
- Second receiver: RX2. Second frequency on RX1's panadapter: slice A2.
- Split: put RX2 (or a second slice) on the transmit frequency and transmit on it.
- RIT and XIT: the same names, beside the frequency.
- RF power: DRIVE, in the TX popup.
- Mic gain: MIC, in the TX popup.
- Speech processor: Config > TX Audio.
- Monitor: Mon.
- Antenna switch: Ant.
- Menu system: Config.

## What's different
You can see the band instead of tuning across it. A weak signal shows as a line in the waterfall before you can hear it, so you can click straight to it.

The filters are also far steeper than crystal filters, and you can set their edges to any width.
"""),

        ("Tuning", """
## Ways to tune
- Wheel: over the panadapter, each click moves one tuning step. Over the frequency, the digit under the pointer lights up and the wheel moves that digit (10 Hz, 1 kHz and so on); over the dots it moves by the step. This works in the mini window too. A sideways scroller works as well, more slowly.
- Click: click a signal on the panadapter to go to it. The click lands on the nearest whole step; untick Snap clicks to step at the bottom of the Step menu to go exactly where you click.
- Type: click the frequency, type it and press Enter. Esc cancels.
- Band button: choose a band.

## Tuning step
The highlighted digit is the one your step moves (until the pointer is over the frequency, when the digit under it lights up instead). Use Step beside the frequency to change it. 1 kHz or 500 Hz suits SSB; 10 Hz or 1 Hz is fine tuning.

## Lock
The padlock stops tuning from here, so you can't bump the dial. Software using CAT or TCI can still tune it.

## Memories
Mem, beside Band and Mode, opens 48 memories in three tabs, A, B and C, of 16 each, the same on every band. Click one to tune to its frequency and mode. Right-click one (long-press on a touch screen) to store the frequency and mode you're on; that replaces what was there. An empty one says Open. When the popup closes each tab sorts by frequency, lowest first, left to right; memories stay on their own tab. Mem opens on the tab you used last.

## Moving the display
Drag the panadapter to slide the band under the display. With CTUN on, a drag that reaches the end of the span pauses for a moment, then the tuned frequency moves to the middle of the display so you can keep going.

CTUN changes what a click does. With it on, the display stays still and only the receive frequency moves, so you can tune across a section of band without the picture sliding.

## Seeing more or less of the band
- Span sets the full width the radio takes in, from its sample rate. A wider span shows more of the band and uses more computer power.
- Zoom spreads part of that span across the display. Click it to go between full span and zoomed. Right-click to set the span, from full at the left end of the slider, and Center, which sets where the dial sits across the display (left, center or right). Center applies with CTUN on — it gives the dial room to roam inside the frozen window — and the dial stays centred with CTUN off. Ctrl+wheel over the spectrum (⌘+wheel on a Mac) or a trackpad pinch zooms too; the dial stays where it is while you zoom. With RX2's pan on, each panadapter has its own span and Center: the Zoom button and its sliders show and set those of the panadapter the controls are on, and Ctrl+wheel zooms the panadapter the pointer is over. RX2's Center takes effect once RX2 is zoomed in.
"""),

        ("Mini window", """
The view button, at the right end of the line under the panadapter, steps to the small window on its third click (or right-click it and choose Small window). That swaps the main window for a small one you can keep in a corner of the screen. Drag its edges to any size and everything scales to fit.

- The frequency tunes with the wheel, or click it to type one.
- Below it are the signal, power, SWR and ALC meters.
- MUTE turns red while the audio is muted.
- TX is green and turns red while transmitting. It only transmits while you hold it down, and it unkeys when you let go or click away.

The small arrows at the top right, or closing the mini window, bring the main window back. If MOX or TUNE is already on, TX does nothing.
"""),

        ("Touch screens and small screens", """
On a small screen, such as a radio's 1024 by 600 front panel, SimpleHPSDR shows a layout with large buttons instead of the desktop one. Config > Radio > Layout chooses: Automatic uses it on screens narrower than 1080, or pick Desktop, Touch or Retro. Everything in it works with a mouse too.

To change layout without opening Config, use the view button. In the touch layout it's beside ☰ at the top left: tap it and pick the desktop layout (controls below or at the side of the panadapter), the small window or the retro front panel. In the desktop layout, right-click the view button under the panadapter and choose Touch layout.

## On screen
- Top: the drawer (☰), the view button, band, mode, the frequency, the meter, MOX and TUNE.
- Bottom: volume (AF), drive (DRV), Mute, REC, filter, NB, NR, step and RIT. Tap the DRV button for a larger drive slider. With more than one slice on, the volume becomes one slider per slice, Pan takes the drive slider's place, and the drive is set from the DRV button.
- ☰ opens a drawer with everything else, in four tabs: Receive, Transmit, Slices and Station. Receive has the filter close-up, the noise buttons, squelch, AGC, the front end (ATT, Auto ATT, Pre, antennas), the display controls and the dial position. Transmit has VOX, PS and Amp with their settings, the CW keyer, and the drive, tune drive, mic gain and monitor level. Slices has RIT and XIT, RX1 and RX2, A1⇄A2, DUP, + and Lock VFO. Station has Radio… (the radio picker), Config, the station guide, the CW window, the mini window, Full screen, the antenna analyser, the signal analyser, the wideband view, and the ID timer with CW ID. Quit is at the top of the drawer, beside ✕: tap it, then tap again within 4 seconds.

## Tuning
- Drag the frequency sideways: each 20 pixels is one step. The wheel works too.
- Tap the frequency for a keypad: type the number, then press MHz or kHz.
- Tap the spectrum to tune; drag it to slide the band. Let go while still moving and it glides on and slows down.
- Pinch the spectrum to zoom (two fingers, or a Mac trackpad), use − and + in its corner, or Ctrl+wheel (⌘+wheel on a Mac).
- Lock beside the frequency stops tuning from the screen. Dial position in the drawer's Receive tab sets where the dial sits across the spectrum.

## Long press
Holding a finger still for half a second does what a right-click does: on Band it opens the band stack, on the spectrum the slice menu, on most buttons their settings. With a mouse, holding the button down on a button does the same.

## Other windows
While the touch layout is on, Config, the station guide and the other windows open with the same large controls, and on a small screen they fill it.
"""),

        ("Retro front panel", """
The retro layout runs SimpleHPSDR from a drawn front panel in the style of a classic 1990s HF transceiver: knobs, keys, a fluorescent display and an analogue meter scale. It is only another way of working the same radio. Every setting it changes is the same one the desktop layout changes, and switching back loses nothing.

To open it, right-click the view button under the panadapter and choose Retro layout (front panel), pick Retro (front panel) from the touch layout's View button, or choose Retro in Config > Radio > Layout. Automatic never picks it. Starting the app with --retro opens it for one run. To leave, right-click anywhere on the panel: the menu has Desktop, Touch, Small window and Config, and turns the panadapter on or off. MENU on the panel opens Config.

The panel scales with the window and keeps its shape, so make the window larger to read the small lettering. Hover over any knob, key or lamp for what it does in SimpleHPSDR.

## The panadapter
SCOPE, a small key under the display, shows RX1's panadapter on a monitor standing on the radio, or hides it so the window is the panel alone. Click the spectrum to tune, use the wheel to tune, Ctrl+wheel (⌘+wheel on a Mac) to zoom, and right-click it for the slice menu, as in the touch layout. RX2's panadapter isn't shown in this layout.

## Knobs and keys
- Turn a knob with the mouse wheel, by dragging up (clockwise) or down, or with the arrow keys once it has focus. Knobs that stand for a setting follow it: change the volume elsewhere and AF turns.
- Click a key. A lit LED means that function is on.
- The large knob tunes the slice in use by the tuning step; FINE makes it 1 Hz a click, and F.LOCK locks the frequency. M.CH/VFO.CH tunes in 10 kHz steps, and the 1 MHz keys jump a megahertz.
- Controls the app has no counterpart for (the NOTCH knob, AF VBT, ANTI, CAR, PROCESSOR OUT, SCAN, TF-SET, TF-W, M/S, TX M.CH and the SUB NB level) still turn and click; their tooltip says "not connected".

## The display
- The large frequency is the slice in use; the SUB row is the other of A and B. The annunciators show the mode, filter, RIT, XIT, split, lock, memory mode and so on.
- The top meter row is the S-meter on receive and output power on transmit. On transmit the middle row shows SWR, ALC or compression: METER SWR/COMP steps between SWR and compression, METER ALC picks ALC. Compression is an estimate.
- A line of small grey text under the display repeats the app's status messages, such as a knob's new value.
- DIM dims the display only.

## Bands, entry and memories
- The band keys go to 160, 80, 40, 30, 20, 17, 15, 12 and 10 m, back where you last were on each; 29 MHz goes to 29.000. 60 m and 6 m are reached by direct entry.
- Direct entry: press ENT, key the digits on the band keys, then ENT again. A number below 100 is in MHz, above it in kHz. CLR cancels.
- QUICK MEMO M.IN saves your frequency to the band stack; MR recalls the band's saved frequencies in turn, newest first.
- MEMORY M.IN: press once and choose one of the 48 memories with M.CH (the status line names each), press again to store; CLR cancels. M▸VFO recalls the chosen memory. RX M.CH turns on memory mode, where the M.CH knob steps through the stored memories; M▸VFO goes back to the VFO.

## Two slices
- A is slice A1. B is the second slice: A2, or B1 on radios with one slice per panadapter.
- RX A and RX B choose which slice you listen to and tune; RX B turns B on (on your frequency) if it's off. TX A and TX B choose which slice transmits: with RX on A and TX on B you are working split, and SPLIT shows on the display. They only select; nothing is keyed.
- SUB turns B on or off. TX VFO/SUB tunes it, and SUB AF sets its volume. A=B copies the slice in use to the other; RX↔SUB swaps them.

## Receive
- AF is the volume; RF is the AGC threshold (AGC-T), the nearest thing to an RF gain. SQL fully anticlockwise is squelch off; turn it up and squelch comes on at that level.
- AGC: OFF is fixed gain, AUTO automatic AGC, FAST, MID and SLOW manual AGC at that speed.
- ATT steps 0, 6, 12 and 18 dB; any step above 0 turns the preamp off. AIP is lit while the preamp is off; pressing it turns the preamp on and ATT to 0.
- NB 1 and NB 2 switch the noise blankers; NB LEVEL sets their shared threshold (clockwise blanks more). NOTCH is the automatic notch.
- The filter: SSB SLOPE TUNE HIGH and LOW move the high and low cuts, and IF VBT sets the width about the middle. FILTER 8.83 steps to the next wider preset and 455 to the next narrower; the display shows the width and the preset.
- RIT and XIT switch the offsets, the RIT/XIT knob moves whichever is on, and CLEAR sets them to zero. PITCH is the CW pitch, KEY SPEED the keyer speed.

## Transmit
- REC/SEND transmits (MOX); AT TUNE sends the tune carrier. While anything is on the air, either key unkeys everything. ON AIR is lit while transmitting.
- PWR is the drive; while the tune carrier is on it sets the tune level. MIC is the microphone gain.
- PROC switches the speech compressor, and PROCESSOR IN sets its gain. The rest of the transmit audio is in Config > TX Audio.
- VOX switches VOX, with GAIN (clockwise is more sensitive) and DELAY beside it. MONI lets you hear yourself on transmit, and the MONI knob sets that level. FULL/SEMI is CW break-in on or off.
- VOICE plays voice keyer message 1 on the air; press again to stop.

## POWER
Not connected, POWER opens the radio picker. Connected, hold it for a second to disconnect and choose another; a short press only says so.
"""),

        ("Reading the display", """
## Panadapter
The upper graph shows signal strength across the band, with frequency left to right and level up the side. The flat grassy line at the bottom is the noise floor. Anything standing above it is a signal or interference.

## Waterfall
The lower part shows the same thing over time, with new rows arriving at the top. Brighter colours are stronger. SSB looks like wandering streaks, CW like dashes, and AM like a bright line with sidebands either side. Steady vertical lines are usually carriers or birdies.

## On the display
- The red line is slice A1's frequency; every other slice has its own colour.
- The shaded band is your receive filter: what you can hear.
- The yellow line is the AGC threshold.
- A red band is a manual notch. Point at one and it lights up: drag it to move it, and the wheel widens or narrows it.

## Close-up
The close-up, beside the filters, shows 6 kHz from the dial as audio frequency (3 kHz in CW), with the receive filter shaded. It's the best place to see how a voice fits in the filter.
- Drag the filter's edges in it to set the low and high cuts. The box along its top shows them in Hz.
- Move the mouse over it: a line follows the pointer and a flag beside it shows the audio frequency there.
- The area under the trace is coloured like the waterfall, so the strongest part of the audio stands out.

Right-click it (long press on a touch screen) for its options. They're remembered.
- Fill: Waterfall colours (the default) or Plain, a single shade under the trace.
- High resolution (on by default; off by default on a Raspberry Pi, where it is extra work for the processor): the engine works out a fine spectrum just for the close-up, instead of cutting it from the panadapter. You see the separate tones in a voice, a CW signal as a narrow spike, and carriers and hums sharply. Off, it uses the panadapter's coarser picture, the same as before.
- Detail (with High resolution): 4, 2 (the default) or 1 Hz. Finer detail looks back over a longer stretch, about a second at 1 Hz, so it reacts more slowly. 4 Hz follows speech best; 1 Hz is for spotting a carrier or hum exactly.
- Averaging: 0.05 to 3 seconds. Short (the default) follows every syllable; a second or more shows where the signal's energy usually sits, which helps when setting the filter edges. Reset puts it back to the default.

If the engine can't give the high-resolution picture (an older engine, or it stops coming), the close-up quietly falls back to the panadapter's and tries again a minute later.

## Adjusting the picture
- Auto keeps the display range on the noise floor. It's on by default and needs no attention. Floor lift, in the Display popup, raises the noise up off the waterfall while Auto is on: 0 leaves it at the bottom of the trace.
- Display sets the range by hand, the resolution, the waterfall speed and POP.
- POP makes the waterfall follow the noise floor, which lifts weak signals out of it.
- Config > Colors changes the spectrum line, the fill under it (colour and strength, solid or a gradient into a second colour with its own strength, starting and ending at heights you pick), the background (plain or fading), the grid, the shading over the receive filter (colour and strength) and the waterfall colours. Custom… beside each colour picks any colour you like. "Back to the original colours" undoes it all.
- The dotted bar between the panadapter and waterfall drags to change their sizes.
"""),

        ("Bands and modes", """
## Bands
Click the band button and choose. Each band remembers where you were. Each band and mode together remember settings such as the filter, AGC, drive and noise tools, which come back when you return to that mode. Changing mode never moves the dial.

Right-click the band button to save the current frequency, or recall one you saved. It works like a set of memories for that band.

## Modes
Click the mode button to choose.
- LSB: voice below 10 MHz, by amateur custom.
- USB: voice above 10 MHz, and most digital modes.
- CWL and CWU: CW, listening below or above the carrier. See the CW topic.
- AM: full-carrier broadcast and amateur AM.
- SAM: synchronous AM. It locks to the carrier, which holds up better when a signal fades.
- FM: narrow FM, usually 10 m and up.
- DIGL and DIGU: for digital modes. DIGU is the usual choice for FT8 and similar. Audio passes straight through in both directions: SimpleStudio, the mic expander, transmit EQ, compressor, CESSB, CFC, leveler and phase rotator stand aside, as do receive noise reduction, blankers, notches, squelch, RX Lev and the receive EQ. Their buttons keep your settings for other modes. NB, NR, ANF, SQL, RX Lev and the AF EQ button are dimmed instead of lit while they are on but left out (on the Retro panel, the NB and NOTCH lamps are dim).

## AM and FM options
Right-click the mode button in AM, SAM or FM. AM has broadcast-style transmit settings. FM has narrow deviation, CTCSS tones, reverse and the 1750 Hz tone burst.
"""),

        ("CW", """
Choose CWL or CWU with the mode button, and a WPM button appears beside the filters.

## Your paddle or key
Connect it to the radio. Right-click WPM to choose a straight key or iambic A or B, and to set the speed, weight, CW pitch, sidetone level and paddle direction. The wheel over the WPM button changes speed at any time.

Break-in means keying transmits by itself, and the radio drops back to receive after the hang time. Lower hang times let you hear between words.

## Sending from the keyboard
Click WPM to open the CW window, which stays open beside the main window. Type and press Enter, or press a macro. Both transmit straight away, so have your antenna or dummy load connected. Stop or Esc ends it at once and drops anything queued, and so does turning MOX off. Edit macros in the same window.

CWT, in the CW window, tunes onto the strongest CW signal in or near the passband, so it sounds at your CW pitch. It works in CWU and CWL and transmits nothing.

## Keying from the keyboard
No key handy, or just practising? The keyboard can act as a straight key or a paddle. It's for slow sending and practice, as keyboard timing isn't as steady as a real keyer.

To set it up:
1. Turn on the TCI server in Config > CAT & TCI. The keyboard keys the radio through it.
2. Choose CWU or CWL, with Break-in on (right-click WPM).
3. Click WPM to open the CW window, then tick Keyboard keying. It's off each time the app starts.

Then, with the CW window in front and the cursor not in a text box:
- Space is a straight key: the tone follows your finger.
- The left arrow sends dits and the right arrow sends dahs, at your WPM. Hold one to repeat it, or both to alternate. Reverse paddles swaps them.
- Esc stops everything.

These transmit straight away, so have your antenna or dummy load connected.

Transmit stays on between elements so the relays don't click on each one. For the arrows that's the Hang time (right-click WPM), and for the spacebar it's at least 700 ms, or twice Hang time if that's longer.

Your mic is muted while this happens and comes back after transmit drops, so your voice can't go out between elements. If the app stops mid-way, the mic is put right at the next connect.

For safety, a key can't stay down for more than 3 seconds, it lifts if you click away from the CW window, and keyboard keying won't start while MOX or TUNE is on.

## Reading CW
Press Decode in the CW window to show the active slice's CW as text. The box beside it picks the decoder. Engine is the radio engine's own: it prints each character at once and does well on a clean, steady signal with a narrow filter. DeepCW is a neural-network decoder that copies weak, fading and hand-sent CW far better, but prints about 2 to 4 seconds behind. DeepCW takes its audio from the TCI server, so turn that on in Config > CAT & TCI first. It isn't available on Intel Macs. With Words ticked, word spaces the decoder missed are put back (CQSSK1XMK1XM reads CQ SS K1XM K1XM); a run is only split when every piece is a known CW word, callsign, report or number.

## Tuning and filters
In CW the frequency shown is the carrier of the signal, and the filter is centred on the dial. Click a signal on the panadapter, or tune until it lines up with the dial line, and you'll hear it at the CW pitch.

The close-up beside the filters is your tuning indicator. It spans 3 kHz in CW, and its dial line sits at the CW pitch, not at 0. Tune so the signal's peak sits on that line, in the middle of the shaded filter, and you're on frequency.

Use a narrow filter, 200 to 500 Hz.

CW pitch, in the WPM button's right-click menu (the PITCH knob in the Retro view), sets the tone you like to listen at, from 200 to 1200 Hz; 600 is the usual. It is one setting for both directions: your sidetone plays at it, and a station on the dial comes out at it. So a station that sounds the same as your sidetone is on your frequency. Changing it doesn't move the dial or what you transmit; the filters stay centred on the new tone.
"""),

        ("Filters", """
A filter sets how wide a slice of the band you hear. Narrow it to remove a neighbour, and widen it for better audio.

## Choosing one
Click a filter button. Each mode has its own set, and the highlighted button is the one in use.

## Setting the edges
Drag the handles in the close-up beside the filters. In USB, LSB and CW there are two: the low and high cuts. In AM, SAM and FM there's one, and both sides move together. The box along the top of the close-up shows the low and high cuts in Hz as you drag. Right-click the close-up (long press on a touch screen) for its colours, high resolution, detail and averaging; "Close-up" under Reading the display describes them. A long averaging time shows where a voice's energy usually sits, which makes the edges easy to place.

As a guide: 2.4 to 2.8 kHz for SSB voice, 200 to 500 Hz for CW, 6 to 10 kHz for AM.

## Your own filters
Right-click a filter button to edit its width and label, then Save. Reset to default puts it back.

## Filter shape
Config > Filters sets how steep the filters are, as a number of filter taps: Soft is 1,000, Normal 2,000 and Sharp 4,000, and the list goes up from there. More taps give steeper edges but add delay and use more computer power. Minimum phase keeps the delay down at high tap counts. The TX shape is one of the two biggest transmit delays, and Config shows the estimate as you change it.
"""),

        ("Receiving", """
## Volume
- AF sets the overall level. With more than one slice on, it becomes one slider per slice, each setting that slice's own level on top of the overall level, which stays where you left it. Click a slice's label to mute just that slice; the label dims while it's muted. If A1 is muted when the other slices come off, its mute moves to the main Mute button.
- Pan, the slider under the slices' sliders, puts the receivers in different ears on stereo speakers or headphones. In the middle all are in both ears. With RX2 on, it sets RX1's slices (A1, A2) against RX2's (B1, B2): slide it left and RX1 moves to the left ear and RX2 to the right, all the way for a full split; slide it right for the other way round. With RX2 off it sets A1 against A2 the same way. It works on this computer's sound output, not on the radio's own speaker or headphone jack.
- Mute silences the receiver.
- REC and the voice keyer: see Recording and the voice keyer.
- SQL is the squelch. Click for on or off, and right-click for the level. Adaptive follows the band noise, so you don't have to reset it. It goes by slice A1's mode: with A1 in DIGU or DIGL it is off for every slice.
- RX Lev brings weak stations up to a steady listening level. Right-click it for its settings. Auto uses the engine's own values. Custom lets you set the target level, the most boost it may add, how fast it comes up (attack), how fast it backs down (release), and how long it holds before backing down (hang). Like adaptive squelch, it is off while slice A1 is in DIGU or DIGL.

## Receive EQ
The AF button beside the volume slider is the receive EQ. Click it for on or off (blue = on). Right-click it (long press on touch) for ten sliders from 60 Hz to 5 kHz, ±20 dB, that shape what you hear on every slice: cut the low end to make a weak SSB signal clearer, or lift the treble on a muffled station. Flat puts them all back to 0 dB. The EQ stays out of DIGU and DIGL so decoding programs get plain audio, and it's remembered between sessions.

## RFG: preamp and attenuator
Click RFG to open the front end. ATT is the attenuator; Pre steps through preamp, 0 dB and 10 to 30 dB of attenuation. Auto ATT adds attenuation by itself if the receiver overloads, and is best left on. On a noisy band, attenuation can improve what you hear: if the noise drops and the signal doesn't, keep it.
- OVL, a red tag after the RFG controls, lights while the receiver's ADC is overloaded. Add attenuation, or leave Auto ATT to do it.
- LNA, left of RFG, appears on 6 m on radios that can switch it, such as the G2. It turns the radio's low-noise preamp and 6 m filter on or off. Turn it off if a strong nearby signal overloads the receiver; 6 m then goes through the bypass path. Like ATT, it follows the Rx2 jack when a slice uses it.

## AGC
AGC keeps the audio level steady as signals change. On the AGC button, blue is automatic. Grey is manual, where you choose the speed: slow for steady voice, fast for quick changes such as CW. Right-click AGC for automatic AGC's setting: how far above the band's noise it sets the threshold. 20 dB is usual; lower brings weak signals up, along with the noise.

Threshold, on the same right-click, is much like RF gain on an analogue radio. Raise it until the yellow line sits just above the noise. Moving it turns automatic AGC off.

## Noise tools
- NB is the noise blanker, for sharp pulses such as ignition or power-line noise. It works best on strong impulses, and too much can distort strong nearby signals.
- SNB, the fourth choice on NB, is the spectral noise blanker. It works on the audio inside the passband rather than the whole received band, so it can catch clicks that NB1 and NB2 miss, such as weaker or closely spaced ones. One blanker is on at a time.
- NR is noise reduction, for steady hiss. NR1 to NR4 and NNR are different methods, so try each. A little goes a long way: too much sounds watery.
- ANF removes steady tones automatically, such as carriers and tuner-uppers.
- APF is the audio peak filter for CW. The button appears in CWU and CWL. It puts a narrow peak in the receive audio at your CW pitch, so the station you are tuned to stands out from the noise and from its neighbours. Right-click it (⚙ APF on the touch layout) for Width, Gain and Tune. It follows the CW pitch, and each receiver has its own.

NB and NR have settings on a right-click. The popup shows the settings of the one that's on (or the last one used), so choose NB2 or SNB first to adjust it. Rest the pointer on a setting for a short explanation. Reset to defaults puts back everything the popup shows and leaves the other blankers' settings alone.

## Noise blanker settings
Both blankers watch for samples that stand far above the average level, and cut a short stretch out around each one. NB1 leaves silence in the gap. NB2 can fill it, which often sounds smoother. Each has its own timing settings; the threshold is one setting for both.
- Threshold: how far above the average a sample must be to count as a pulse. Lower blanks more. Too low and strong signals are taken for noise and chopped, which sounds rough and can put splatter-like noise beside strong stations. Start at 20 and lower it until the pulses go.
- Lead: how long before each pulse the blanking starts, 0.01 to 2 ms. A pulse has already begun by the time it is detected, so the blanker looks slightly ahead. Raise it if a tick remains at the start of each pulse.
- Hang: how long the blanking continues after each pulse, 0.01 to 2 ms. Lead and Hang together are the nearest thing to a pulse width. Raise Hang for wider pulses, or ones that ring on, such as an electric fence or some power-line noise. Everything blanked is signal lost as well, so use the smallest value that works.
- Slew: how quickly the signal fades into and out of each gap, 0.01 to 2 ms. A longer fade is smoother but lengthens the blanked stretch.
- Averaging: how long the blanker averages the signal to find the level the threshold is measured from, 10 to 500 ms. Shorter follows fading faster. Longer is steadier when pulses come close together.
- Fill gap with (NB2 only): Silence leaves a hole, as NB1 does. Sample before and Sample after hold the last good value from that side of the pulse. Average of both sides holds the mean of the two. Interpolation draws a straight line across the gap and is usually the least audible.

The defaults are 0.05 ms for Lead, Hang and Slew, 50 ms for Averaging, and Silence. On a wide panadapter span the receiver samples faster, so short times resolve more finely; at the narrowest span 0.05 ms is only two samples.

## SNB settings
SNB looks at the receive audio inside the passband. It predicts each sample from the ones before it, and a click is something the prediction misses by far. The click's samples are then rebuilt from the signal on either side, rather than left silent. SNB works at 12,000 samples a second, so its times move in steps of about 0.08 ms.
- Threshold: how far above the background a click must stand to be blanked (k2 in WDSP and Thetis, default 20). Lower blanks more. Too low and parts of the signal itself are rebuilt, which dulls speech and smears CW.
- Background: how strong a sample may be and still count toward the background level, as a multiple of the median (k1, default 8). Lower keeps the clicks themselves out of the background, which helps in heavy noise; higher suits a band with only the odd click.
- Lead and Hang: how much is blanked before and after each click, 0 to 1 ms (default 0.17 ms, two samples). Raise them if part of each click still gets through.
- Bridge: clicks closer together than this are blanked as one, gap included, 0 to 2 ms (default 0.83 ms). Longer suits bursts of clicks; shorter keeps more of the signal between them.

SNB is off in the digital modes along with the other noise tools.

## Manual notches
ANF hunts for tones by itself, and a manual notch stays exactly where you put it, which takes a steady tone out more deeply. Right-click ANF, press Add on panadapter, then click the tone. The panel sets each notch's width (try 50 Hz for one carrier), and Remove or Clear all takes them away.

On the panadapter, point at a notch and it lights up, with its frequency and width beside the pointer. Drag it to move it onto the tone; the wheel over it widens it (up) or narrows it (down), from 20 Hz to 1 kHz. A click on a notch without dragging still tunes there.
"""),

        ("Two receivers and split", """
SimpleHPSDR has two panadapters, RX1 and RX2, and each can carry two slices: A1 and A2 on RX1, B1 and B2 on RX2. You hear every slice that's on at once. Each slice is a full receiver of its own — mode, filter, noise blanker and reduction, ANF and AGC are all independent per slice, and the controls always act on the slice that's blue.

## Slices
RX1 and RX2 are the two panadapters. Clicking RX2 turns on B1 only. A2 and B2 are optional second slices, and they come and go in any order: A2 doesn't need RX2, and B2 needs B1 (RX2 on). B1 comes off after B2, and turning RX2 off takes B2 with it. To add a slice, right-click RX1's panadapter for Add slice A2 or RX2's for Add slice B2, or click + in the touch drawer's Slices section, which adds the first of A2, B1 and B2 that is off. From the panadapter the new slice opens on the frequency you right-clicked (the menu names it); from the drawer's + it opens on the frequency you're tuned to. Either way it takes the active slice's mode, filter and volume, and the controls. The ✕ on a slice's small frequency display turns that slice off again (B1 can't come off while B2 is on; turn RX2 off to remove both). Every slice costs a full receiver's worth of processing, so keep an eye on the CPU readout — on a Raspberry Pi two slices is comfortable, four is the most there is.

On most Protocol 2 radios A2 and B2 have a receiver of their own, so they can tune anywhere, other bands included, and use the Rx2 jack like any slice. Protocol 1 radios get one slice on each panadapter, A1 and B1, with no A2 or B2.

## Radios with two receivers: A2 and B2 on a shared span
A few Protocol 2 radios, such as the Brick 3, have only two receivers, and those go to A1 and B1. On them A2 and B2 work a different way: each listens inside the stretch of band its panadapter's first slice has already captured, so A2 lives inside RX1's span and B2 inside RX2's. They are full slices otherwise, with their own mode, filter, noise controls, AGC and volume, and either can transmit.

- A2 and B2 can be tuned anywhere inside their panadapter's span (how wide that is depends on the Span setting: about 80 kHz either side of the centre at 192 kHz). At the edge they stop, and the status line says so. To take one further, tune or drag its panadapter's first slice.
- When A1 (or B1) is tuned away, or the panadapter is dragged, so that the second slice is left outside the span, it keeps its frequency and goes silent. Its tag and its small frequency display read "out of span", and it comes back by itself when the span covers it again.
- With CTUN off, the span follows A1 (or B1) as you tune it. Turn CTUN on to hold the span still while both slices move inside it, which suits working split.
- A2 and B2 hear the same antenna as their panadapter's first slice, so they have no ANT button of their own.
- On the G2 panel and the Dial, the B controls act on A2 on these radios, as they do on radios with four receivers.

RX1 and RX2 beside the frequency pick the panadapter: the VFO, band, mode and filter then act on that pan's most recent slice, shown by the A1/A2 (or B1/B2) badges beside them — blue has the controls, red edge transmits. Click a badge to give that slice the controls; right-click it for more (transmit on it, mute it, remove it). RX2's first click turns it on; RX2 outlined in blue is on and waiting. A click or the wheel on a panadapter gives its slice the controls too, and a click on a slice's tag on the panadapter does the same.

Squelch, RX Lev and RX EQ are one setting each, shared by all slices. Each slice's small display shows its filter, NB/NR and AGC at a glance, so the slices you're not controlling stay readable.

In the touch layout, RX1, RX2, the + slice button and A1⇄A2 are in the drawer (☰) under Slices, and a long press or right-click on the spectrum offers the same. A1⇄A2 swaps A1's and A2's frequencies; on radios with one slice per panadapter it swaps A1's and B1's.

## The small frequency display on each panadapter
Each slice that's on shows its frequency, mode and (in grey) its filter, NB/NR and AGC at the top right of its panadapter. The wheel over it tunes that slice, and a click lets you type a frequency. The TX mark is red on the slice that transmits: click another slice's TX mark to transmit there. When the two panadapters are on the same band, each also flags where the other pan's slices are.

## Working split with two receivers
1. Tune RX1 (slice A1) to the DX station.
2. Click RX2 and tune B1 to where they're listening.
3. Click TX on B1's small frequency display.

You now transmit on B1's frequency while hearing everything. Click A1 to put the controls back on the DX station; transmit stays on B1 until you click another slice's TX mark. Split works on one panadapter the same way, with A2 instead of RX2.

## RIT and XIT
These move receive (RIT) or transmit (XIT) a little without moving the dial. Click to turn on or off, use the wheel for 10 Hz a click, and right-click to clear. RIT works on slice A1 only.

## ADC assignments
Radios with two ADCs (ANAN-7000DLE, 8000DLE, G2 and similar) have two receive inputs: the main antenna (ADC0) and the Rx2 jack on the back (ADC1). Radios with one ADC have nothing to assign, and show no input button. If you know Thetis's ADC assignment grid, there isn't one here: you choose an input for each slice instead, and the rest is done for you.
- Every slice starts on the main antenna.
- A1's input is the RX antenna: ANT1 to ANT3, or RX2 for the Rx2 jack (the Ant button's RX menu; RX ant in the touch drawer). Like the other RX antennas it is remembered for each band, so a receive-only antenna on the jack can be the RX antenna on 160 and 80 m only. Transmit still uses the TX antenna. Config > Antennas has the same choice for every band at once.
- To move a slice to the Rx2 jack, click ANT on its small frequency display. The button reads Main or Rx2 jack, and clicking switches between them. B1 also has this button in the desktop's antenna area (B1 input in the touch drawer).
- A2 and B2 can be moved too, except on radios with only two receivers (see above), where they hear whatever their panadapter's first slice hears and have no ANT button.
- B1's choice is remembered between sessions, and A1's for each band. The other slices go back to the main antenna when you restart or change the slice layout.
- Diversity (the Div button beside Ant) combines the two inputs by itself, so it needs no assignment. It needs an antenna on each input.

## Diversity
On a radio with two receive inputs, diversity adds the main antenna and the Rx2 jack together on RX1 (the A slices). One of the two is scaled (gain) and turned (phase) first, so a signal or noise arriving from one direction can be made to cancel, or to add up.
- Div, beside Ant on the desktop layouts, turns it on and off (blue = on). Right-click Div, or choose Tools > Diversity, for the phase and gain tool. The button only shows on radios that can do it.
- Touch layout: Div is under Front end in the ☰ drawer; hold it, or tap Diversity under Station, for the tool. Retro layout: the THRU/AUTO key turns it on and off (its lamp is lit while on), and a right-click on it opens the tool.
- In the tool, drag the dot on the circle: its angle is the phase and its distance from the centre is the gain (the solid ring is gain 1). The wheel turns the phase a degree a click; Shift and the wheel changes the gain by 0.01. The sliders and number boxes below do the same, and the gain box goes up to 5.
- Main input is ANT1 to ANT3 for this band, the same setting as the Ant button's RX. The second input is always the Rx2 jack. (With RX2 chosen as the band's RX antenna, diversity still combines both inputs while it is on.)
- Reference is the input left as it arrives; gain and phase act on the other one.
- Rx2 jack ATT: the Rx2 jack's own attenuator, 0 to 31 dB. While diversity is on, the main window's ATT sets the main input only, so set the jack's here. A small or receive-only antenna usually wants 0 dB.
- Listen to: Both is diversity. Main or Rx2 jack alone lets you compare the two antennas.
- To null a noise: tune to it, compare Main and Rx2 jack and set the gain so it is about as strong on both, then turn the phase for the lowest reading on the Signal bar and trim the gain. Flip 180° turns a null into a peak.
- The settings are kept between sessions. A null holds near the frequency it was made on; another band needs its own.
- ATT and Pre follow the input, as described under The Rx2 jack.
- PureSignal's feedback receivers are looked after by the app. There is nothing to assign for them.

Coming from Thetis: the grid's rows are the slices, so each slice's ANT button is its row, and Main and Rx2 jack are ADC0 and ADC1.

## The Rx2 jack
To have a slice listen on an antenna plugged into the Rx2 jack, such as a receive-only antenna, set it to Rx2 jack as above. The Ant button then lights and shows which slices are on the jack. With nothing in the jack, a slice set to it goes quiet. The jack is a receive-only input, which the radio grounds while transmitting; any slice can still be the transmitting one, and transmit always leaves by the TX antenna. While a slice on the jack has the controls, ATT and Pre set the jack's own attenuator (ATT shows Rx2), and Pre steps 0, 10, 20, 30 dB: the preamp belongs to the main antenna. Auto ATT looks after both inputs.

## Amp
The Amp button, with the transmit controls, tells SimpleHPSDR whether your amplifier is in line.

Config > Amp says what else the button switches, so the amplifier really is in or out:
- Nothing: only the limits change. A key cable on the radio's PTT OUT jack keys the amplifier on every transmission and software can't stop that, so put the amplifier in standby yourself before you turn Amp off.
- A radio output: move the key cable from PTT OUT to one of outputs 1 to 7. That output is on while transmitting with Amp on, and never with Amp off.
- An RF2K-S amplifier: give its network address. Amp on puts it in operate and Amp off puts it in standby. Amp only goes off once the amplifier confirms standby, and the button follows the amplifier if you switch it at the amplifier.

- Amp on (blue): Drive and Tune can't go above the amplifier's maximums. Right-click Amp to set them, one for Drive and one for Tune, from your amplifier's rated drive. They're also in Config > Amp.
- Amp off: the sliders go to the radio's full power.

Each setting remembers its own Drive and Tune levels, so switching Amp brings back the levels you last used that way. Levels are kept per band, and separately for sideband (USB and LSB together), CW, AM, FM and each digital mode.

Amp can't be switched while transmitting. Take care with Amp off when it switches nothing else: if the amplifier is still in line, full drive can overdrive it.

## DUP
DUP, at the bottom of the TX button's popup, keeps you hearing the receivers while transmitting. It needs a separate receive antenna or a slice on another band, or the radio's own signal will overload them.
"""),

        ("Transmitting", """
Before you transmit, make sure an antenna or dummy load is connected to the antenna the band uses.

## Keying
- MOX transmits until you click it again.
- TUNE sends a steady carrier at the tune level, for antenna tuners.
- VOX transmits when you speak. Right-click it to set the threshold against your mic level, and the delay after you stop. It works in voice modes, turns off when you disconnect, and is off each time the app starts. Use headphones: there's no anti-VOX, so sound from speakers can key the radio. Mon pauses while VOX is on unless you use headphone mode (see "VOX and Mon" below).
- Your microphone's PTT or a foot switch works too, once it's set in Config > Station.

## When transmit stops by itself
The engine protects the radio, and a red banner in the main and mini windows says why it stopped you. It stays until you click Dismiss or transmit again.
- SWR too high: SWR stayed above the limit for half a second. Check the antenna and tuner before transmitting again. The engine always stops MOX at 2.5:1, and TUNE at 6:1 above 35 W. You can set a lower limit for MOX, and an amber warning before it, in Config > Amp.
- TX timeout: you were keyed longer than the limit in Config > Amp. An amber warning appears shortly before, while you can still unkey. It goes when you do.
- Out of band: with Block transmit set in Config > Station, your band plan doesn't allow the frequency or mode, so transmit stopped or never started. With Warn only, an amber banner tells you instead and you stay on the air. General Coverage does neither.
- External fault: hardware connected to the radio reported a problem.

VOX turns itself off after any of these, so it can't key straight back into the same fault. PS CAL, queued CW and two-tone stop too. If you use a paddle, it stays off until you transmit once some other way, such as MOX.

## The TX button
The TX button, with the transmit controls, opens three levels:
- DRIVE sets output power. It's your RF power control.
- TUNE sets the power used by the TUNE button. Keep it low.

Each slider shows a percentage of its full travel and the power in watts. With a maximum drive set in Config > Amp, the top of the slider is that maximum.
- MIC sets microphone gain, with a level meter.

Set MIC by speaking normally and watching the meters. Aim for steady ALC movement rather than maximum. If your audio sounds harsh, turn it down.

## Meters while transmitting
- PWR is output power, from the radio's own meter. That meter can read low, so check it against an external one. Config > PA can correct it.
- SWR is how well the antenna matches. Stop and check if it's high.
- ALC shows how hard you are driving the limiter that holds the signal at full scale. The mark on the bar is 0 dB, its threshold. Green, from the left, is your voice peaks still under it, and the number says how many dB short (−6 dB). Past the mark the bar carries on in amber and the number turns positive (+4 dB): how far over you are, which is how much the ALC is turning you down. Reach the mark and go a few dB over on peaks; red, from +10 dB, means turn the mic gain down. On FM it shows deviation (DEV) instead, red when over full deviation.
- With no audio the ALC bar is empty. If it never reaches the mark you are not driving the radio to full output: raise the mic gain or the processing.

## More meters
The small button at the left edge of the meter box opens the extra meters: a row under the top row, or two columns under the main meters when the controls are at the side. Click it again to close them. Hover over any meter for what it reads.

On receive:
- snr, the number at the right of the signal row, is how far the signal in the filter stands above the noise, in dB. It is always shown, and is measured on slice A1 only. Use it to compare antennas, or to see whether a noise tool really helped.
- AGC is the gain the AGC is applying right now. It falls as signals get stronger.
- INPUT is the peak level of everything reaching the receiver from the radio, in dBFS, where 0 is overload. Orange from −12, red from −3: add attenuation.

On transmit, in the order the audio passes through them:
- LVLR is the gain the leveler is adding to your speech, up to the Leveler setting in Config > TX Audio. It dips on loud syllables: that is the levelling. A bar that never dips means the leveler is acting as a plain gain. It is empty while you are silent.
- CFC is how far the CFC is turning the audio down. Its bar grows leftwards from the right end.
- COMP is the peak level leaving the speech compressor.
- OUT is the peak level of the finished signal sent to the radio. Peaks belong just under 0; red above 0 is clipping.
- REF is reflected power in watts. Full scale is a quarter of the radio's rated power.
- MOD is AM modulation depth, positive and negative peaks, in percent. It reads only in AM and SAM. Aim for peaks near 100%; red is over 100%.
- TEMP is the PA temperature on a Hermes Lite 2, and appears only on that radio. Orange from 50 °C, red from 55 °C.

LVLR, CFC and COMP read "off" while that stage is off.

## Hearing yourself
Click Mon to step through Mon, TX Mon, Mon+TX and off.

- Mon is for setting up your transmit audio, without transmitting. You hear your mic after all the processing in your transmit profile (EQ, leveler, compression and the rest), just as it would go on the air, so you can adjust and listen at the same time. Receive audio is muted while Mon is on.
- TX Mon lets you hear yourself while you transmit. Between overs you hear receive as usual.
- Mon+TX does both: you hear your processed mic all the time, receiving or transmitting. Listening to yourself before and during an over shows whether RF is getting into your transmit audio: a buzz, hum or distortion that appears only when you key up is RF feedback. Receive audio is muted while it's on.

In CWU and CWL there's nothing for the monitor to play, so you hear the CW sidetone and receive instead, with Mon on or off.

Use headphones. Right-click for the level.

## VOX and Mon
While VOX is on, Mon is paused: its button goes dark but keeps your setting, and the status bar says so. Turning VOX off brings Mon back as you had it.

This is because VOX listens to your mic, and Mon plays your voice. Through speakers, even quiet ones, the mic hears Mon. VOX takes that for you still talking: it keys the radio on its own, and with TX Mon the transmit audio keeps VOX open, so the radio stays keyed sending that feedback until you unkey it. Pausing Mon while VOX is on means VOX only ever hears you. To hear yourself, turn VOX off and use MOX or your PTT.

Headphones must be used to monitor during VOX. With headphones on, right-click VOX and tick Headphone mode: Mon and TX Mon then keep working while VOX is on. Leave it off if you ever use speakers.

## VOX delay
The VOX delay is how long transmit stays on after you stop speaking. A short delay gets you back to receive sooner, which suits a fast-moving group. A long one keeps transmit on through the pauses between phrases. It starts at 300 ms. If VOX drops in the middle of your sentences, lengthen it. Going much below 300 ms gains little, because your last word is still on its way out of the transmit processing.

When VOX lets go after a pause there is little or nothing left to send, so the radio returns to receive quickly. The RX resume delay (Config > Amp) is separate. It only keeps receive audio muted for a moment after any unkey, so you don't hear the switch back.

## Protection
Config > Amp has a transmit timeout that drops transmit if you stay keyed too long, and a maximum drive that sets the top of the DRIVE and TUNE sliders.
"""),

        ("Transmit audio", """
Config > TX Audio holds everything that shapes your voice, in the order it's processed. All of it is optional. Every section is open on the page: scroll down to follow your audio from the microphone to the transmitter.

## Profiles
Save your settings under a name and load them later: one for DX, one for ragchewing. Default is built in and can't be overwritten. A profile holds only what's on this TX Audio page, and it applies in every mode, so make a separate profile if you want different settings for AM, say. CW and FreeDV don't use the TX filter. PureSignal settings aren't part of a profile, so the internal or external coupler stays as set in Config on every band and mode. In the two desktop layouts the TX button beside the filter buttons shows the profile in use; click it to load another without opening Config.

## Sharing a profile
Export… saves the chosen profile to a .shtx file you can send to another SimpleHPSDR user, by email or a group, say. They press Import…, pick the file, and the profile is added to their list and loaded at once. Their own profiles are kept: if the name is taken, the imported one gets a number. A profile holds only TX audio settings, nothing about your radio, its power or its calibration, so it's safe to share. Export writes the profile as last saved, so press Save first if you've changed something.

## TX filter
Sets how wide your signal is. "TX filter follows the RX filter" ties it to your receive filter. In AM, SAM and DSB the receive filter covers both sidebands, so your audio goes up to half its width: a 10 kHz AM filter sends audio up to 5 kHz. In AM and SAM the low cut still applies either way, as the modulator's high-pass: to change it, untick follows, set the low cut and save your profile. Otherwise set both by hand: the high cut goes up to 10 kHz (8 kHz of audio in FM). 2.8 kHz is a usual SSB width; wider is for AM and wide-band SSB, where the band and your licence allow it.

## SimpleStudio
A set of studio effects for your microphone that you put in any order you like. It works on your voice first, before everything else on this page. Tick SimpleStudio at the top of the page to switch it on and open its window; untick it and your audio goes straight through, as if it weren't there. Show brings the window back if you closed it.

Across the top of the window is the chain: your mic on the left, the rest of TX Audio on the right, and your effects in between, in the order they work. "+ Add effect" puts a new one at the end. On each effect, the tick box switches just that one in or out (it fades, so it never clicks), the arrows move it earlier or later, and ✕ removes it. Click an effect to see all its controls below. You can have up to eight, and the same effect twice.

The effects:
- Parametric EQ: six bands, each a bell, a shelf or a cut. The curve shows the result, and its numbered points are handles: drag one for that band's frequency and gain, turn the wheel over it for Q (width), double-click it to put its gain back to 0. The grid below shows the same values to type in.
- Compressor: evens out loud and quiet. One knob does it all; Full controls gives threshold, ratio, attack, release and makeup gain.
- De-esser: softens harsh "s" sounds. Listen plays only what it is watching, to find the frequency.
- Multiband compressor: four compressors, one for each part of the voice, with crossovers you set.
- Noise gate: shuts off the room between words.
- Expander: turns the room down between words more gently than a gate.
- Broadcast leveler: slowly rides your level to a target loudness, and holds still in silence.
- Safety limiter: nothing leaves above its ceiling. A good last effect.
- Reverb: a room around your voice. A little goes a long way on the air.
- Gain: a plain level trim.

The meters beside the controls show the level going into and out of the chosen effect, and how much it is turning down. They move whenever this window is open, without transmitting; turn on Mon to hear your chain as well. In DIGU and DIGL the chain is bypassed: a banner in the window says so and the meters stay dark.

SimpleStudio sits before the mic gain, so its meters read your microphone as it arrives. Everything after it (expander, equalizer, leveler, CFC, speech processor) still works as before; if SimpleStudio does a job, turn the same job off further down, or the two will add up. The Presets menu has ready-made voice chains to start from. The chain is saved in your TX profile. Digital modes, CW and tones bypass it.

## Mic expander
Turns the room noise down between your words, before the rest of TX Audio works on your voice. Set it up first: the stages after it add gain, and would bring the noise up with the speech.

There are two types, and only one runs at a time:
- SimpleExpander turns quiet sound down gradually, more the quieter it is. Threshold is the level below which it starts; Ratio is how steeply it turns down (2 is gentle, 10 acts like a gate); Most reduction is the furthest it will ever go. Attack is how fast it opens when you speak, Hold how long it waits after you stop, Release how slowly it closes. It adds no delay.
- Gate (WDSP) switches between full level and a fixed cut (Reduction). It measures the 500 to 1500 Hz part of your voice before mic gain, so its threshold reads lower than the mic meter.

To set either one: turn on Mon (or transmit into a dummy load), open the section and watch "Level now". Stay silent and note the reading: that is your room. Put the threshold a few dB above it, then speak and check that your quietest words still pass.

"Silence Mon when the mic is idle", at the top of the page, is off to start with. Ticked, Mon goes fully silent after 1.5 seconds of quiet until you speak again. That only affects Mon while you are not transmitting, never what goes on the air, and it hides the room noise you set the expander against, so leave it off while setting up.

## Phase rotator
Evens out the peaks in a voice, so it's easier to process.

## Equalizer
Shapes the tone of your voice. The graphic view has ten sliders. Tick Parametric for six bands instead: drag a numbered point for frequency and gain, and use the wheel over it for Q. Bands 1 and 6 can be a pass filter or a shelf. The dashed line is what the radio actually does; very narrow bands can come out a little shallower.

## Leveler
Keeps your level steady as you move around the mic. It's the first thing to turn on.

## CFC
A compressor working across the whole audio range at once. Compression in dB is the gain given to quiet sounds, and everything is held to the same ceiling, so more dB means more compression. Post gain then shapes the result.

CFC adds delay: the FFT size sets how much, from about 16 ms at 2048 to about 166 ms at 16384. Config > TX Audio shows the total delay as you change it.

## Speech processor
Compressor and CESSB add talk power. Use them lightly.
"""),

        ("PureSignal", """
Every amplifier distorts a little, which splatters onto nearby frequencies. PureSignal samples your transmitted signal, compares it with what it should be, and corrects for the distortion, for a much cleaner signal.

## Setting it up
The first time you turn on PS, a guided setup opens. It asks where the sample comes from, reminds you to connect a dummy load and set your usual power, then calibrates. You can run it again any time from the PS right-click or Config > PureSignal.

To recalibrate by hand: connect a dummy load, right-click PS and press PS CAL. It keys the radio in short two-tone bursts until PS turns green. While it runs the display centres on the transmitting slice and zooms in on the tones, and your zoom, CTUN and Center come back when it finishes.

After that you rarely need PS CAL again. While you transmit, PureSignal keeps adjusting the correction from your own speech, about once a second, so it follows changes in power and band by itself. The PS right-click shows when it last did.

## Remembered for each band
"Remember the correction for each band" (PS right-click) is on to start with. After an over that updated the correction, it is saved for the band you are on. Next time you connect, or come back to that band, PureSignal starts from the saved correction, so your first words are already clean, and it carries on adjusting from there.

Run PS CAL again, or Reset calibration in Config > PureSignal, after you change amplifier or how the sample is taken: the saved corrections belong to the old setup. Reset also forgets them.

## In CW
PureSignal isn't used in CW. A CW signal is sent straight to the radio and doesn't pass through the correction, and a single keyed tone has no splatter of the kind PureSignal removes. While you send CW it stands still: it keeps the correction it has, changes nothing, and picks up where it left off on your next voice transmission. The PS panel says "Not used in CW" and the PS button is yellow. 2-TONE and PS CAL work in any mode.

## The PS button
- Green: on and correcting your signal.
- Yellow: on but not correcting yet. Transmit for a few seconds, or run PS CAL.
- Grey: off.

## Also on the right-click
- 2-TONE transmits a test signal.
- IMD: while 2-TONE transmits, the PS panel shows how far the 3rd- and 5th-order intermodulation products sit below the tones (IMD3, IMD5, in dBc; more negative is cleaner). With PureSignal on it measures your amplifier's real output (the PS sample) and holds the correction off for the first 2.5 seconds to measure your signal without it: leave 2-TONE on about 20 seconds and the panel says whether PureSignal is correcting, and shows IMD3 without it, with it and the difference. This is only a test and a readout: your voice transmissions aren't held or changed. 2-TONE centres the transmitting slice's panadapter, zooms in to measure and puts your zoom, CTUN and Center back when it stops. PS CAL doesn't measure IMD: its bursts are too short, and PureSignal is still learning during them. Use 2-TONE from its button after PS CAL to see the result. If the panel says to zoom in, the tones are too close together on screen to measure; the 2-TONE button zooms for you.
- "Correction updated" shows the last time PureSignal adjusted the correction, or that it started from the one saved for this band.
- "Remember the correction for each band": see above.
- The status box shows the feedback level (FB), which is best around 128 to 181.
- A line in plain words says what PureSignal is doing and what to do if it's stuck.
- "Signal peak" and "HW peak" should be close. HW peak is the level your radio reads at full output, and it stays the same from day to day. With 2-TONE the signal peak is 98% of it. PS CAL and 2-TONE measure it and set it for you. If it's a few percent off, PureSignal still works but cleans up less.
"""),

        ("Recording and the voice keyer", """
## Recording
REC, beside TX, opens a small tape deck over the bottom of the waterfall. Click REC again to put it away; it stays open while you use the rest of the radio.
- RX / MIC picks what ● records: RX is what you hear on the active slice after the receive filter; MIC is your microphone, for voice keyer messages such as your CQ or call.
- ● starts and stops recording (red while recording). The counter shows the time.
- The name box shows the recording ▶ plays: the newest unless you choose another from ▾. Type in the box to rename it. ▾ lists them all; ✕ deletes one (click twice).

## Playing back
▶ plays the chosen recording through your speakers; receive is muted while it plays. ■ stops it.

Turn on TX (it goes red) and ▶ transmits the recording instead, at the TX level set by the spinner (dB). It keys like MOX, with all the usual checks, and MOX or ■ ends it. A recording of the receiver goes out as heard, through the TX filter only; a microphone recording goes through your mic gain and transmit processing like live speech. At 0 dB a recording matches your own voice level on the ALC.

Right-click REC for the full list: rename, delete, listen, transmit and Open folder. Recordings are WAV files in Music/SimpleHPSDR.

## The voice keyer
The four grey voice keyer buttons each transmit one recording. Right-click one (long press on touch) to give it a label and choose its recording. Click it to transmit, at the recorder's TX level; it's red while on the air, and a second click or MOX stops it. A button with nothing assigned is dimmed.

Keys: ⌘1 to ⌘4 on a Mac, Ctrl+1 to Ctrl+4 on Windows and Linux, or F5 to F8 (on a Mac hold fn, as F5 is dictation).

On the touch layout REC is beside Mute: tap it to record, long press for the recordings. To have the voice keyer there too, tick "Voice keyer buttons on the touch layout" in REC's long-press panel: four buttons appear at the right of the waterfall, above the bottom row.
"""),

        ("FreeDV digital voice", """
FreeDV is digital voice in an SSB-width channel. SimpleHPSDR uses RADE, FreeDV's newest mode: it decodes received speech in place of the usual audio, and turns your voice into a RADE signal when you transmit. The older modes (700D, 700E, 1600) aren't included.

## Getting started
1. Set your callsign in Config > Station. RADE sends it at the end of each transmission, so other stations see who you are.
2. Tune to a FreeDV frequency (14.236 MHz is a common one) and choose FreeDV in the Mode menu.
3. Talk normally at your usual mic gain, and watch the box on the waterfall.

FreeDV uses LSB below 10 MHz and USB above, and USB on 60 m, as other FreeDV stations do. SimpleHPSDR follows this by itself.

## The FreeDV box
On the waterfall it shows whether a RADE signal is in sync, its SNR, and the callsign the other station sends at the end of their over. While you transmit it shows your mic level as a bar: green is good, red means too loud, so turn the mic gain down.

## Settings
Right-click the Mode button while it shows FreeDV (long press on touch):
- Squelch: keeps quiet when no RADE signal is in sync, instead of playing warbling noise. Hold sets how long it stays open through a brief loss of sync. Min SNR, if set, also keeps it closed below that signal-to-noise ratio.
- TX level: how hard the RADE signal drives the transmitter. Lower it if ALC shows: RADE needs a clean signal.
- Mic gate: silences the room between your words, so background noise doesn't become garble at the far end. Opens at and Hold set when it opens and how long it stays open.
- Level my voice (mic AGC) and Mic tone (EQ): optional shaping before the encoder.
- Back to defaults restores the engine's own values.
"""),

        ("Antenna analyser", """
Tools > Antenna Analyser (touch: ☰ > Station > Analyser) sweeps SWR across a band or range and draws it.

## Measuring with your radio
"This radio" uses the radio's own SWR bridge. It transmits a low-power carrier, about 5 W, stepping across the range, so it asks before it starts:
- Put an amplifier on standby or bypass first.
- It transmits through the antenna selected for that band. To test the analyser itself, sweep a dummy load: it should show a flat line near 1.0.
- Every frequency is checked against your band plan before it keys; a range outside your licence is refused.
- If your radio gives too little power at the low setting, the analyser raises it a little by itself until the bridge can read it, and puts your TUNE power back afterwards.
- The radio goes back to your frequency when the sweep ends. Stop ends a sweep at once.
A Hermes-Lite 2 uses its built-in analyser instead.

## Measuring with a NanoVNA
Plug the NanoVNA in by USB, choose NanoVNA, pick its serial port and press Connect. It measures without transmitting, and also shows impedance (R + jX). Pick only the NanoVNA's port: your radio's CAT or an amplifier's port could be upset by it.

## Reading the result
- The graph shows SWR on a log scale, with lines at 1.5, 2 (dashed), 3 and 5. The band is shaded and the lowest point is marked.
- Move the pointer over the graph to read the frequency and SWR at any point (and R + jX from a NanoVNA).
- Beside it: the lowest SWR and where, return loss, the bandwidth under 1.5, 2 and 3, and impedance and Q when the source measures them.
- Through a manual tuner, the dip shows the tuner's setting: SWR rises as you move away from where it was tuned.

## Saved sweeps and calibration
Every sweep is saved in the list on the right: click one to show it again, or delete it. Calibration (open, short, load, thru) appears only for sources that need it.
"""),

        ("Signal analyser", """
Tools > Signal Analyser (touch: ☰ > Station > Signal) shows how good an SSB or AM signal is: the one you are listening to, or your own while you transmit. It only listens: nothing on the radio changes, and it needs the TCI server on (Config > CAT & TCI).

## What it looks at
- In receive: the signal on the active slice's dial. Tune it in as you would to listen.
- While you transmit: your own signal, as RX1 hears it. It is taken off the air side of the radio, so it includes what the radio's amplifier does to it. An external amplifier comes after that point and isn't seen.
- The line at the top says which. The signal has to be inside RX1's span: with the transmit slice on another band, put A1 there for the check.

## The envelope scope
The top picture is the signal's strength from moment to moment, mirrored about the centre line as a modulation monitor shows it, newest on the right. Scope sets how much time it shows; Hold freezes everything to study it.
- SSB speech should be a row of peaks of different heights with rounded tops. Tops cut off level at the yellow peak line are flat-topping.
- AM is a band about the green carrier line. The outer, dimmer shape is the upward peaks; the bright inner band is the downward ones. The bright band closing to the centre line means the carrier is being cut off: over-modulation. The red line is 100% upward.

## The spectrum
The lower picture is the spectrum round the dial (the red line), averaged while the signal is there, with its peak hold in grey. The green shading is the channel the signal belongs in: your TX filter when it is your own signal. Energy outside the shading is splatter. Move the pointer over it to read frequency and level.

## The readings
Each has a mark: green is good, blue is worth knowing, amber is worth a look, red is a problem, grey can't be judged. The text under each says what it means and what to change.
- Signal: whether it is strong enough to measure. A received signal needs about 20 dB over the noise.
- Peaks and Density (SSB): whether the peaks are clipped, and how much average power there is for the peak power. Peaks held level with a clean spectrum are ALC or a speech processor at work; with splatter they are clipping.
- Modulation, Loudness and Carrier (AM): the upward and downward peaks in percent, the average between them, and whether the carrier holds its level while you talk. The depth is measured against the carrier itself, inside your RX filter (4 kHz at most, so a station 5 kHz away doesn't count), and only while the carrier is steady. Downward peaks past 100% mean the carrier is being cut off.
- Loudness is the average modulation while there is speech. The target for voice is 40 to 55%: loud without sounding squashed. Under that is natural but quieter (add leveler or compression, not drive); over 65% takes heavy processing and is tiring to listen to. Ten points is under 2 dB to the listener.
- Noise reads as modulation, so its share is taken out. "about" in front of the figures means noise is a good part of them; "too noisy to measure" means noise alone would read over 30%, which happens below roughly 20 dB over the noise. A narrower RX filter helps. Weak amateur AM signals often can't be measured; a strong broadcast station can.
- Impulses: shown when very short spikes (static, electrical noise nearby) are reaching the receiver. They are counted and left out of every reading, as a noise blanker would, because a spike a few millionths of a second long can be twenty times the signal and would set every peak figure. If they show while you transmit into a dummy load, they come from inside the station.
- Bandwidth and Tone: the audio range the signal carries, and the balance of highs and lows.
- Splatter: how far below the signal the energy outside its channel is. Below about -35 dB is clean.

## Getting a fair reading
- Talk normally for five seconds or so: the readings cover the last few seconds.
- On a received signal, fading and neighbouring stations upset the readings; they are a guide, not a verdict. Your own signal is free of both.
- TUNE and 2-TONE are steady tones, so the speech readings are left out; the splatter reading still works.
- If the Receiver reading says overloaded, the receiver is distorting and nothing else can be trusted: add attenuation.
"""),

        ("Wideband view", """
Tools > Wideband View (touch: ☰ > Station > Wideband) opens a window showing 0 to 60 MHz at once, straight from the radio's receiver. It only looks: your frequency, mode and display carry on as they are, and the radio stops sending the wideband data a few seconds after you close the window. It needs a Protocol 2 radio.

## What it shows
- A trace on top and a waterfall below, with the amateur bands shaded and named. The red line is where your receiver is tuned.
- The level scale follows the signals by itself.
- Move the pointer over it to read the frequency and level.
- While you transmit the picture holds still.

## What it's good for
- Hunting noise: arcing or a failing insulator raises the floor everywhere, a solar inverter or switching supply makes a comb of evenly spaced lines, and a single carrier is one line. Switch something off and watch.
- Overload: it shows what reaches the receiver after its filters, such as AM broadcast stations or a strong local, when the overload light comes on.
- Your antenna and tuner: the noise floor rises where they're tuned and falls away either side.
- Band activity at a glance: busy FT8 spots, a contest, 10 m opening, or which shortwave broadcast bands are alive.

Each point covers several kHz, so it shows where signals are, not the signals themselves; weak signals near the noise don't show.
"""),

        ("Keeping the load down on a Raspberry Pi", """
A Pi has little processor to spare. When it runs short, the first sign is clicks in the receive audio. Two settings make the most difference:

- Noise reduction: use NR2, not NNR. NNR runs a neural network, and that is heavy work. On a Pi 5 receiving at 192 kHz, the receiver's signal processing took about half of one processor core with NNR and about a seventh of one with NR2. NR off costs least of all. Right-click NR to choose the method.
- Leave the close-up's High resolution off. It starts off on a Pi. With it on, the engine works out a second, fine spectrum just for the filter close-up. Right-click the close-up to change it.

The figures are from one Pi 5. A Pi 4 or CM4, such as the one inside the original G2, is slower, so both settings matter more there.
"""),

        ("ANAN G2 on its own Pi", """
The ANAN G2 has a Raspberry Pi inside (a CM4 in the original G2, a CM5 in the newer one) with its own screen. SimpleHPSDR can run there, beside the G2's p2app, which talks to the radio's hardware. It installs from the same arm64 package on Raspberry Pi OS Bookworm or Trixie. The full steps are in the docs (g2-pi.md) on GitHub.

## Setting it up
- p2app must be running, with its panel option (p2app -p). The G2's own autostart can start it; turn off piHPSDR's autostart if it's there, as only one program can use the radio.
- SimpleHPSDR can start at login a few seconds after p2app, and opens in its touch layout, full screen.
- Pick the G2 in the radio list; if it isn't listed, type 127.0.0.1 as the address and choose ANAN-G2 or G2-1K.

## The front panel
The G2's knobs and buttons work through p2app: the original G2 panel (on GPIO v1 or v2) and the G2V2 / G2 Ultra panel. This works with SimpleHPSDR on the G2's own Pi or on another computer. Tick Use the front panel in Config > Hardware; SimpleHPSDR listens for p2app on port 19090, which can be changed there. The VFO knob tunes; the other controls start with piHPSDR's layout. Config > Hardware > G2 FRONT PANEL shows whether p2app has connected and which panel it found, and lets you give any knob or button another job.

## Quitting
Tap Quit at the top of the ☰ drawer, then tap it again within 4 seconds. On the original G2 panel, holding FCN quits too; on any panel, "Quit SimpleHPSDR (hold)" can be given to a button in Config.
"""),

        ("Ulanzi Dial", """
A Ulanzi Dial (model D100H) can be a tuning knob and eight buttons for SimpleHPSDR. It connects over Bluetooth; its cable only charges it. On a Mac only, for now.

## Setting it up
- Pair it in the Mac's Bluetooth settings, where it appears as "Ulanzi Dial".
- In Config > Hardware > ULANZI DIAL, tick "Use the dial".
- The first time, macOS asks to allow SimpleHPSDR under Input Monitoring and Accessibility, in System Settings > Privacy & Security. Allow both, then quit SimpleHPSDR and open it again.

Ulanzi's own app is not needed.

## If the dial stops working after an update
macOS gives its permission to one exact copy of SimpleHPSDR. After an update it can still list SimpleHPSDR as allowed and yet refuse it, without asking again. The dial is paired and "Use the dial" is ticked, and nothing happens. To put it right:
- Open System Settings > Privacy & Security > Input Monitoring, select SimpleHPSDR and press the minus button under the list to remove it.
- Do the same under Accessibility.
- In Config > Hardware > ULANZI DIAL, untick "Use the dial" and tick it again. macOS asks again: allow both.
- Quit SimpleHPSDR and open it again.

If SimpleHPSDR can't be removed from those lists, open Terminal and enter these three lines, then carry on from the third step:
tccutil reset ListenEvent com.kc2rgw.simplehpsdr
tccutil reset Accessibility com.kc2rgw.simplehpsdr
tccutil reset PostEvent com.kc2rgw.simplehpsdr

## While SimpleHPSDR runs
As it comes, the dial changes the Mac's volume, sends media keys, types Ctrl+C, V, Y and Z, and clicks the mouse. While SimpleHPSDR runs with the dial on, none of that reaches the Mac: the dial belongs to SimpleHPSDR, whichever window is in front. Quit SimpleHPSDR and the dial is its old self again. Without the Accessibility permission, pressing the dial in and turning it still clicks the mouse.

## What the controls do
The dial has three jobs, and the three buttons on top choose between them. The status line says which is chosen.
- Top left, then turn: tune.
- Top centre, then turn: volume.
- Top right, then turn: zoom.
- Press the dial in and turn: tune ten steps at a time.
- Press the dial: mute.
- Left side buttons: band up (top) and down (rear).
- Right side buttons: mode up (top) and down (rear).

Tuning follows your hand. A careful turn moves one tuning step for each click of the dial. Turn faster and each click moves several steps, up to twenty. Spin it and let go, and the frequency glides on and settles, like a flick of the panadapter; turn the dial again or press any of its buttons to stop it. A locked frequency doesn't move.

Every button and each of the dial's jobs can be given something else in Config > Hardware > ULANZI DIAL, from the same list as the ANAN G2's front panel: filters, slices, RIT, noise reduction, bands and more. MOX and TUNE are in that list; nothing is set to transmit unless you choose it.
"""),

        ("Clock and ID timer", """
The clock at the bottom right shows your local time and UTC.

## ID timer
Click ID beside the clock to turn on a reminder at each even ten minutes on the clock, while connected to a radio. Config > Station can make it every 5, 15, 20, 30 or 60 minutes instead; the marks still fall on the clock (every 15 minutes is :00, :15, :30 and :45).
- Grey at 00:00: off.
- White: counting down.
- Green: from 5 seconds before the mark to 5 seconds after.

If you're transmitting at the mark, it waits and plays when you unkey.

It plays on this computer's speakers and never goes out over the air. Config > Station has the interval, the sound, your own .wav, the volume and a Test button.

## CW ID
Right-click ID and choose Send my callsign in CW automatically (in the touch layout: CW ID in the drawer). Your callsign then goes out in Morse as a tone mixed into your voice, at least every 10 minutes of operating. It needs your callsign in Config > Station.
- The box reads CW ID and counts down to the next ID.
- next over (green): an ID is owed and goes out when you next talk.
- sending (green): it's on the air now. If you unkey mid-ID, it finishes first.

It never keys the radio by itself: it only rides on your own SSB, AM or FM transmissions, not CW or digital modes. Turning it off sends one last ID on your next over. Config > Station sets its speed (20 WPM at most), tone, level and interval.
"""),

        ("Your station", """
Config holds settings you set once. Changes take effect as you make them, and Undo changes puts every page back to how it was when the window opened.

## Antennas
Ant, under the panadapter, picks this band's transmit and receive antennas. Config > Antennas shows every band at once.

## Radio, PA and calibration
- Radio: your radio model, the light or dark theme, and the layout (desktop, large buttons for touch screens, or the retro front panel).
- Colors: the spectrum and waterfall colours.
- PA: rated power, each band's PA gain, automatic calibration and correction from an external meter.
- Calibration: S-meter trim, frequency correction using WWV, and overload protection.

## Setting the power output
Output is Rated power × the DRIVE or TUNE percentage, with each band's PA gain setting how hard the radio is driven to get it. A higher PA gain means less drive for the same setting. Leave Rated power at your radio's real figure. To limit power, use Maximum drive in Config > Amp: at 100 W rated, 25% tops out at 25 W.

The stock gains are a sound starting point. Reset to stock on the PA page puts them back at any time, and also clears any calibration and PWR correction.

## Calibrating with the radio's meter
Config > PA > Calibrate evens out the bands automatically, using the radio's own power meter.
1. Connect a dummy load rated for 50 W carriers to the transmit antenna port of every band.
2. Turn off any external amplifier.
3. Press Calibrate, tick both confirmations and press Start calibration.

The radio keys a carrier at 10, 25 and 50 W on each HF band in turn. Stop ends it at any time and puts the settings back. If only some bands pass, you choose whether to keep those; the others are left as they were.

It needs a band plan with every HF band including 60 m, set in Config > Station. If it says the band plan has no legal frequency, choose your licence class or country there.

It uses the radio's own power meter, so the bands end up even with each other, but that meter can be several dB out, which can leave real power well above what's shown. Check with an external meter afterwards. Run PS CAL again too, since PureSignal is turned off for the run.

On some radios the meter reads several dB low, and calibrating then pushes real power well above what's shown. On those, skip Calibrate and use the stock gains with the external meter steps below.

## Correcting power with an external meter
If you have a meter you trust, this puts real output and the PWR display right.
1. Key TUNE into a dummy load, at 10 W for example.
2. Note what TUNE is set to, what PWR reads, and what your meter reads, then unkey.
3. Enter them under External meter on the PA page and press Apply.

Apply shifts every HF band by the gap between what you asked for and what your meter read, and corrects the PWR display by the gap between PWR and your meter. Then check at a higher power. Run PS CAL again afterwards, since drive has changed. Applying a shift replaces any calibration on those bands with a single gain.

## Audio
Config > Audio chooses your speakers and microphone: a computer mic, or the radio's mic jack with its boost and bias. On Windows, ASIO can be used with an audio interface.

If your radio has a speaker or headphone jack, choose Radio speaker jack as the speaker output to hear receive audio there instead of on the computer. Changing to or from it restarts the engine and reconnects, which takes a few seconds. Mon can't play while it's chosen.

## External amplifier
Config > Amp sets the delays that protect its relays. Pre-key delay holds back RF until the relays close, and Config > Outputs switches its bands through the radio's outputs.

RX resume delay keeps receive audio quiet for a moment after you unkey, so you don't hear the switch back. It starts at 33 ms. If you hear a click or thump from a relay-switched amplifier on each unkey, raise it a little. It doesn't protect the amplifier, so a longer setting only delays hearing the other station.

## Options for particular radios
Config > Hardware shows only the options your radio has. On other pages, a jack, bias, antenna relay or receive input your radio doesn't have stays on the page, greyed out.
- Dither and randomizer: can lower unwanted signals made inside the radio. For the ANAN-G2, G2-1K, 7000DLE and 8000DLE, and most radios on Protocol 1.
- Hermes-Lite 2: band volts for an amp, the HL2+ codec, and the four user outputs.
- HL2 IO board (N2ADR): when one is found, its inputs and any fault, an RX and TX antenna for each band (1 is the board's usual antenna; 2 and up only where your board has more wired), and its antenna tuner: Tune (sends a carrier while the tuner asks for it, 15 seconds at most), Bypass and Stop. If the board stops answering, transmit stops and a red banner says so; SimpleHPSDR keeps trying it, and the banner goes once the board answers again.
- ANAN G2 front panel: see ANAN G2 on its own Pi.
- Ulanzi Dial (on a Mac): see Ulanzi Dial.
- Anvelina-PRO3: the extra outputs 7 to 10 for each band.

## Palstar HF-AUTO tuner
Config > Antennas shows the tuner's state from W1TR's HF-Auto program. In HF-Auto, choose TCI for the radio and point it at SimpleHPSDR's TCI (Config > CAT & TCI), and turn on its UDP status output to the port shown. Tick "Show the HF-AUTO tuner's status"; if HF-Auto runs on another computer, give its address and press Apply. The page then shows the mode, frequency, antenna, L and C, power, SWR, and whether it's tuned. HF-Auto still does the tuning.

## Also in Config > Station
- Your callsign: sent by FreeDV at the end of each transmission. Type it and press Enter or Save.
- Band plan: the band edges for your region or licence class, or General Coverage for no restrictions. Outside the plan it warns you or blocks transmit, as you choose. PA calibration also uses it; in General Coverage that's the last plan you chose.
- Backup and restore: Back up saves all your settings to one file: radio settings, band memories, PA calibration, filters, Mem memories, colours and TX profiles. Restore replaces your settings with a backup's and restarts SimpleHPSDR. PureSignal's calibration isn't included; it learns again within seconds.
- PTT: the radio's PTT input, or a foot switch on a serial port. Both can be turned off.
- Diversity: combines two receive antennas.
- Transverters: for VHF and up. Each one you turn on gets its own band button, and the frequency shows the band you're really on.
"""),

        ("Other software", """
Logging, digital and contest programs can control the radio through Config > CAT & TCI.

- TCI suits WSJT-X, JTDX, loggers and skimmers. Programs see the radio as SimpleHPSDR.
- CAT is the older method that most logging programs use, over the network or a serial port. It acts as a Kenwood TS-2000, so choose TS-2000 as the radio in the other program.

Turn on the server you need and note the port. Network changes need Apply now; the radio reconnects in a few seconds.

With a USB receiver and a rig link (see "USB receivers and your own rig"), these programs tune your rig through SimpleHPSDR, and can key it once "Key the rig from here" is ticked in Config > Rig.

"This computer only" keeps TCI private. Choose Network only if another computer needs it. The running TCI status shows under the panadapter, beside CPU.
"""),

        ("Troubleshooting", """
## No radio found
Check the radio is on and on this network, and try its address under "Or by address". The radio picker's Network help button lists what a firewall must allow. On Windows, answer yes when asked about StationEngine. On a Mac, allow the Local Network prompt.

## An SDRplay or RTL-SDR receiver isn't listed
An RSP must not be in use by another program. With SDRplay API as the RSP driver in the radio picker, the API must be installed and its service running; with simplersp nothing is needed on a Mac or Linux. An RTL-SDR on Linux needs the librtlsdr package; on Windows, the WinUSB driver from Zadig. See "USB receivers and your own rig".

## The rig doesn't follow, or the app doesn't follow the rig
Config > Rig shows the link's state and what is wrong. The usual causes: another program has the rig's serial port, the speed doesn't match the rig's menu, or no USB receiver is connected (the link only runs with one).

## "Getting ready for first use" won't finish
It's slow, not stuck: around 8 minutes on a fast computer and longer on an older one. If you quit, it carries on from where it stopped next time (on Windows it starts again).

## The radio engine stopped
A window offers Restart engine, which reconnects with transmit off. It's worth keeping engine.log and engine.previous.log from the app's data folder for a bug report.

## Audio or mic problems
Check Config > Audio. If you hear crackling on ASIO, use a larger buffer.

## ASIO won't stay selected
If a driver fails, the app goes back to System audio and the status line on the Audio page says why. Most failures come from one of these:
- Another program has the interface. Many ASIO drivers let only one program use them at a time. Close DAWs, other radio programs and anything else using the interface, then choose ASIO again.
- Windows is using the interface too. If it's the Windows default playback or recording device, some drivers refuse to start. In Windows Sound settings, make another device the default, then choose ASIO again.
- The interface is unplugged, switched off or asleep. Reconnect it and choose ASIO again.
- The driver is 32-bit only, or was left behind when the interface was removed. The status says so. Install the maker's current 64-bit driver, or remove the old one.
- The driver can't run at 48 kHz, which the radio needs. If its own settings lock another rate, open Driver panel and change it to 48 kHz.
If ASIO is selected but you hear nothing or the radio gets no mic, the channels are probably wrong. Speaker output and Computer mic list every output and input the interface has. Pick the ones your speakers and mic are actually plugged into.

ASIO4ALL and other generic drivers work, but use the interface's own driver when it has one.

When the status says "Could not instantiate the selected ASIO driver", it adds a Windows check with an error code. Include that whole line in a bug report.

## Weak or distorted receive
Check RFG: too much preamp near strong signals overloads the receiver. Try attenuation, and leave Auto ATT on.

## Power doesn't match another meter
PWR is the radio's own meter and can read low, and everything set from it inherits that. Compare against a meter you trust, and use External meter on the PA page. If you ran Calibrate and power is higher than shown, press Reset to stock first. Keep drive low until it's sorted out, especially with an amplifier connected.

## End of transmission cut off
Raise the PTT release delay in Config > TX Audio. The engine already holds transmit for the speech still in the chain, and this adds a short extra wait.

## PS won't go green
Run the guided setup from the PS right-click. It starts from your radio's default HW peak, which clears a setting left over from earlier tries. If it still won't lock, the line on the PS right-click says why: the sample too strong or too weak, or the wrong feedback source.

## The Ulanzi Dial stopped working after an update
macOS has to be asked for its permissions again. See Ulanzi Dial, "If the dial stops working after an update".

## Firmware
Click the radio's name, then Firmware. A failed flash can leave the radio needing recovery, so use only the file made for your exact radio, on a wired network, and don't turn anything off until it finishes.

## The radio's network address
A radio gets its address from your router by DHCP, or keeps a fixed one you give it. To change it, open the radio picker (click the radio's name), select the radio and press Network…. The radio mustn't be in use by another program.

- Use DHCP: the router gives the radio its address. Choose this only if something on the radio's network hands out addresses; without it the radio ends up on a 169.254 address.
- Fixed address: type the address. Choose one outside the range your router hands out, so nothing else is ever given it. The window checks it before anything is written: it must be a device address on one of this computer's networks, and nothing may already answer there. An address on another network needs the "Write it anyway" box ticked, because this computer won't be able to reach the radio afterwards.

Press Write, check the summary (the radio's MAC, its address now and the new one), and press Write it.

The radio uses the new setting only after you turn it off and back on. It may answer at the new address straight away, but it can't be connected there until it has been power-cycled, so leave the window open, power-cycle the radio, and wait for "Done: the radio is now at …". A Hermes Lite 2 restarts by itself instead.

If the radio comes back at its old address, the change didn't take. An ANAN-G2 or G2-1K can't be changed here at all: its address is the network setting of the G2's own Raspberry Pi, so set it there.

Setting the address has been tried on an ANAN-7000DLE. On Protocol 1 radios (Hermes, Angelia, Orion on Protocol 1 firmware) and the Hermes Lite 2 it is new: please report how it goes.

If a radio is listed at an address this computer can't connect to, select it and use Network… to give it one on this computer's network, or DHCP. The change is addressed to the radio's MAC and sent to every network this computer is on, so it reaches a radio on the wrong address as long as it's on the same cable or switch. (A Hermes Lite 2 is the exception: it has to be reachable at its current address.)
"""),
    ];
}
