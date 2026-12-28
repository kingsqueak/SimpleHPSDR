# SimpleHPSDR

A clean, simple interface for OpenHPSDR radios, my intention for this project
is "it's a radio". 

The everyday controls stay on screen and
the rest is a click or right-click away. As lean and clean an interface as
possible but allowing for all the functions of the supported hardware.

This radio has a TCI server so any loggers or digital mode software you choose
should integrate well. I have no intentions to integrate non radio functions into
this project.

![SimpleHPSDR on 40 m](docs/main.png)

The same controls can sit in a panel at the side instead, which gives the
panadapter the window's full height. The view button under the panadapter
switches between the two.

![The side arrangement: controls in a panel beside a full-height panadapter](docs/side.png)

Or run it from a drawn front panel in the style of a classic HF transceiver,
with knobs, keys and a fluorescent display: see [Retro front panel](#retro-front-panel).

A lot of work has gone into reducing TX/RX latency in the turnover times, 
improving Pure Signal lock speed and function as well.

Developed on an ANAN 7000DLE MkII over Protocol 2. It also supports ANAN G2s
(including on the G2's own Pi), Hermes-Lite 2s and Brick SDRs. macOS and Linux
packages are available, and for Windows x64 an installer, with ASIO under Config > Audio.

Not affiliated with or endorsed by the Zeus SDR project.

## Features

- **Panadapter and waterfall:** drag to recentre, a zoom slider, an adjustable
  split between spectrum and waterfall, POP waterfall contrast, and a frequency
  readout that follows the pointer. Config > Colors picks the spectrum and
  waterfall colours.
- **Band strip:** along the top of the spectrum, from your band plan: green where
  your licence lets you transmit, red where it doesn't, grey for broadcast bands,
  CB and WWV.
- **USB receivers:** an SDRplay RSP or an RTL-SDR dongle works as a receiver,
  alone or as the panadapter for a conventional transceiver, tuned together
  with it over CAT, TCI, Hamlib or flrig (Config > Rig).
- **Filter close-up:** 0 to 6000 Hz of received audio with draggable filter edges.
- **Two receivers, four slices:** RX1 and RX2 beside the frequency, each with
  its own panadapter and two slices (A1 and A2 on RX1, B1 and B2 on RX2; on
  radios with two receivers, such as the Brick 3, A2 and B2 stay inside their
  panadapter's span, and Protocol 1 radios have A1 and B1 only). Every
  slice keeps its own mode, filter, noise settings and AGC; split and cross-band
  included. With more than one on, AF becomes a slider per slice (click a
  slice's label to mute it), and Pan puts RX1's slices in one ear and RX2's in
  the other (A1 and A2, while RX2 is off).
- **Band and mode memory:** each pair, such as 40 m DIGU, keeps its own
  frequency, filter, AGC, drive, mic gain and noise settings.
- **Memories:** 48 under Mem in three tabs, the same on every band, plus each band's own
  saved frequencies on a right-click of the band button.
- **Noise control:** NB1 and NB2, NR1 to NR4 and neural NNR, with their settings
  on right-click.
- **Receive:** a ten-band receive EQ on the AF button, adaptive squelch, the RX
  leveler, and preamp and attenuator steps with automatic attenuation.
- **Transmit:** PureSignal with one-button calibration and an IMD readout on
  two-tone, CFC, leveler, EQ, phase rotator, monitor and TX audio profiles.
  SimpleStudio adds a chain of studio mic effects in any order you like:
  parametric EQ, compressor, multiband compressor, de-esser, gate, expander,
  broadcast leveler, limiter and reverb.
- **Recorder and voice keyer:** REC, beside TX, records what you hear or your
  microphone, plays it back on the speakers or on the air, and four voice keyer
  buttons (also on the touch layout) each send a recording.
- **CW:** keyer settings, a CW window for sending from the keyboard with macros,
  and a decoder that shows the signal as text.
- **FreeDV RADE** digital voice, with your callsign sent at the end of each
  transmission and its squelch, mic and level settings on a right-click.
- **DRM** shortwave broadcasts, through the SimpleDream decoder.
- **Antenna analyser:** sweeps SWR across a band with the radio's own bridge
  at low power, a Hermes-Lite 2's built-in analyser or a NanoVNA.
- **Station:** CAT, TCI, antennas, band outputs, PA calibration, transverters,
  amplifier timing, the Hermes-Lite 2 and its N2ADR IO board, a Palstar HF-AUTO
  tuner's status, and backup and restore of all settings.
- **Clock and ID timer:** local time and UTC, and a reminder to give your call
  every ten minutes (or 5, 15, 20, 30 or 60, set in Config).
- **SWL:** starts in SAM with a station guide from EiBi, in your local time. Click a
  station to tune it.
- **Firmware loader** for Protocol 2 radios.
- **Two arrangements:** the controls above and below the panadapter, or all of
  them in a panel at its side so the panadapter gets the window's full height.
  The view button under the panadapter steps between them and the mini window;
  its right-click menu also has the touch layout and the retro front panel.
- **Retro front panel:** a layout that looks and works like a 1990s HF
  transceiver's front panel, knobs and all, with the panadapter on a small
  monitor standing on top.
- **Amp button:** says whether your amplifier is in line. On, Drive and Tune
  stop at the maximums you set for it; off, the radio runs to full power. Each
  keeps its own remembered levels, per band and per mode.
- **Mini window:** the view button under the panadapter (third click, or its right-click) shrinks
  SimpleHPSDR to the frequency, the meters, Mute and a TX button that transmits
  while held down. The arrows in its corner bring the full window back.
- **Light and dark themes**, following the system.

Most controls have more behind a right-click. See **Help** in the menu.

<img src="docs/mini.png" alt="The mini window" width="485">

## What's New

### 0.24.1

- **PureSignal corrects better.** HW peak now follows what your radio reads
  at full output, not the peak of your signal, which could leave the whole
  correction a few percent off in level. PS CAL and 2-TONE measure it and set
  it for you. On a 7000DLE with an amplifier, IMD3 went from -45 to -55 dBc.
- **2-TONE compares fairly.** With PureSignal on, it holds the correction off
  for the first 2.5 seconds to measure your signal without it, then with it.
  A radio that corrects quickly was being compared with itself, and the PS
  panel could say PureSignal made things worse. Keep 2-TONE on about 20
  seconds.
- The PS panel says plainly whether PureSignal is correcting.

### 0.24.0

- **A new ALC meter.** One bar with a mark at the ALC's threshold: green is
  your voice peaks coming up to it, amber past the mark is how far over you
  are, red from 10 dB over. The old meter showed the ALC's resting gain as
  if it were reduction, so it read highest with no audio.
- **More meters**, behind the small button at the left of the meter box: AGC
  gain and input level on receive; leveler, CFC, compressor, output level,
  reflected power and AM modulation on transmit; PA temperature on a Hermes
  Lite 2. Each has a tooltip saying what it reads.
- **SNR** is a number at the right of the signal row (slice A1).
- **Safety and correctness fixes** from a code review: the antenna analyser
  can no longer key the radio without asking, noise settings stay with their
  slice, the radio address tool reads leading zeros correctly, and more.
- The engine and TCI refuse connections from web pages.
- Every package carries the full licence texts.

### 0.23.0

- **HDR mode on the RSPdx and RSPdx-R2.** Below 2 MHz the antenna goes past
  the tuner straight to a converter, which copes better with strong medium
  wave and longwave signals. It is on unless you switch it off: the RF
  button has an HDR switch and its width (200 kHz to 1.7 MHz, or following
  the span). With the simplersp driver only. The S-meter reads about 13 dB
  higher in HDR mode than through the tuner.

### 0.22.0

- **VHF and UHF on USB receivers.** The dial goes as high as the receiver
  does: 2 GHz on an RSP, 1766 MHz on an RTL-SDR. The Band menu gets 2 m,
  1.25 m, 70 cm, 33 cm and 23 cm, and a frequency typed with a decimal point
  is MHz (162.4, 446.0). FM is narrow only. The S-meter isn't calibrated
  above HF. OpenHPSDR radios still stop at 60 MHz.

### 0.21.0

- **simplersp, a driver for SDRplay RSPs that comes with the app.** An
  optimized driver, so an RSP needs nothing installed on a Mac or on Linux,
  where it is now the default. Windows keeps SDRplay's API. The RSP driver
  choice is in the radio picker, takes effect at once and is remembered.
- In digital modes the receive tools the engine leaves out are dimmed.

### 0.20.0

- **USB receivers: SDRplay RSP and RTL-SDR.** A receiver on a USB port is
  listed in the radio picker beside the network radios and runs the same
  panadapter, waterfall, filters and noise tools, receive only. An RSP needs
  SDRplay's API 3.15 or later (sdrplay.com/api); an RTL-SDR needs nothing more
  on a Mac or Windows (Zadig's WinUSB driver on Windows), and the librtlsdr
  package on Linux. An RTL-SDR on another computer connects through rtl_tcp.
  The RF button holds the receiver's gain, antenna socket, notch, ppm and
  bias T. An RSPdx or RSPdx-R2 with the simplersp driver uses its HDR mode
  below 2 MHz (a switch and its width are there too). Developed on an RSPdx, an RSP1 and a Nooelec NESDR SMArt v5, on a
  Mac. **Testers wanted** for other RSP models, the RTL-SDR Blog V3 and V4,
  and Windows and Linux.
- **A panadapter for a conventional transceiver.** Config > Rig links a USB
  receiver to your rig, so the two tune together: click the display and the
  rig follows, turn the rig's knob and the display follows, band and mode both
  ways. The receiver mutes while the rig transmits. Links: Kenwood serial CAT,
  a TCI server (590Ctrl and others), Hamlib (any rig rigctld knows; the app
  starts rigctld for you), a rigctld already running, and flrig. Tested on a
  TS-590SG; **reports on other rigs are welcome.** Protect the receiver from
  your transmitter: see Help > USB receivers and your own rig.
- **Key the rig from the app (off until you tick it).** With "Key the rig
  from here" in Config > Rig, MOX and programs using the app's CAT or TCI
  server key the rig through the link, with a time-out.
- **Diversity tool.** On radios with two receive inputs, a Div button beside
  Ant turns diversity on and off, and its right-click (or Tools > Diversity)
  opens a phase and gain tool: drag a dot on a circle to null a noise. It has
  its own attenuator for the Rx2 jack. Also in the touch and retro layouts.
- **RX2 as an RX antenna.** The Rx2 jack is a choice in the Ant button's RX
  menu and in Config > Antennas, remembered for each band, so a receive-only
  antenna can serve 160 and 80 m alone.
- **APF.** A CW audio peak filter button, shown in CW, with width, gain and
  tune on its right-click. It follows the CW pitch.
- **One CW pitch.** A single CW pitch setting now sets the receive tone, the
  centre of the CW filters and the sidetone together.
- **Noise blankers.** SNB, the spectral noise blanker, is a fourth choice on
  NB. NB1, NB2 and SNB have their timing settings in the NB popup (lead, hang,
  slew, averaging, NB2's gap fill), with a reset to defaults.
- **Fix.** The small "more" marks no longer stay drawn for buttons that are
  hidden.

### 0.19.0

- **Network… in the radio picker.** Gives the selected radio a fixed address
  of its own, or puts it back on DHCP. The address is checked first and you
  confirm before anything is written; then power-cycle the radio (a Hermes
  Lite 2 restarts by itself). Tested on a Protocol 2 ANAN; Protocol 1 radios
  and the HL2 are untested, and reports are welcome. Not for the ANAN-G2,
  whose address is set on its own Pi. See Help > Troubleshooting.
- **HL2 IO board banner.** The "stopped answering" banner clears itself when
  the board answers again, instead of staying up after a brief dropout.
- **Help for Mon.** Help and the Mon tooltip now say what Mon, TX Mon and
  Mon+TX are each for.

### 0.18.5

- **CW sidetone while transmitting with TX Mon on.** With TX Mon on, the
  sidetone stopped after the first element once the radio keyed (a paddle
  with break-in, or CW sent from the keyboard or macros). In CWU and CWL the
  monitor has nothing to play, so you now hear the sidetone and receive
  instead.
- **TX profile button.** Both desktop layouts have a TX button after the
  filter buttons showing the transmit audio profile in use; click it to load
  another, as in Config > TX Audio.

### 0.18.4

- **SimpleStudio meters move without Mon.** While the SimpleStudio window is
  open, its meters now show your mic going through the chain even with Mon
  off; nothing is played unless Mon is on, and receive audio carries on.
- **A banner in DIGU and DIGL.** The chain is bypassed in the digital modes,
  so the window now says so in an amber banner instead of showing dark meters.

### 0.18.3

- **Shorter hold when TCI audio arrives late.** If a digital-mode program's
  audio reaches the radio late during an over on a Protocol 2 radio, the
  transmitter now waits only as long as the audio was missing, instead of a
  fixed 20 ms each time. A late reply that used to put a ~21 ms gap on air
  now leaves about 8 ms.

### 0.18.2

- **Clean transmit with TCI audio on Protocol 2 radios.** Digital-mode
  programs feeding audio over TCI (and voice) no longer cause short dropouts
  and phase jumps on an Anan: the radio's transmit buffer is kept at a steady
  level instead of overfilling. TCI and digital overs start 20 ms later to
  give the radio a cushion; voice latency is unchanged.
- **No carrier burst at the end of a TCI over.** When the program's audio
  stops right at unkey, the radio now ends on silence instead of holding a
  carrier on the dial frequency for about 70 ms.
- **TCI receive IQ follows the TCI spec.** Programs that read IQ over TCI
  (DRM decoders, analysers) get it the right way up without mirroring.

### 0.18.1

- **Move and size manual notches on the panadapter.** Point at a notch and it
  lights up, with its frequency and width beside the pointer. Drag it to move
  it onto a tone; the wheel over it widens it (up) or narrows it (down), from
  20 Hz to 1 kHz. A click on a notch still tunes there.

### 0.18.0

- **Retro front panel, a third layout.** SimpleHPSDR drawn as a classic HF
  transceiver: a big tuning knob, band keys, mode keys, dual knobs for AF and
  RF, squelch, AGC, the noise blankers, the filter and the transmit audio, and
  a fluorescent display with the frequency, the SUB receiver and bar meters.
  The panadapter sits on a small monitor on top; SCOPE shows or hides it. It
  is only a skin: every knob and key drives the same setting as the desktop
  layout, and you can switch back at any time. Choose it from the view
  button's right-click menu or Config > Radio > Layout. See
  [Retro front panel](#retro-front-panel).
- **ID timer interval** (Config > Station > ID timer): remind every 5, 10,
  15, 20, 30 or 60 minutes. The clock's marks and the green window follow it.

### 0.17.1

- **Spectrum fill, your way** (Config > Colors). The area under the spectrum
  line no longer has a fixed faint tint: pick its colour and how solid it is,
  from 0 to 100 %. Or make it a gradient into a second colour with its own
  strength, between two heights you choose. A preview shows the result.
- **Filter shading colour and strength** (Config > Colors). The band over the
  receive filter, on the spectrum, waterfall and filter close-up, takes any
  colour and strength; an inactive slice's is half as solid.
- **A1's mute no longer gets stuck.** Muting A1 and then removing the other
  slice left A1 muted with nothing to unmute it; the main Mute button now
  carries it.

### 0.17.0

- **SimpleStudio, a chain of studio effects for your microphone** (Config > TX
  Audio, tick SimpleStudio). Ten effects you put in any order: parametric EQ,
  compressor, de-esser, multiband compressor, noise gate, expander, broadcast
  leveler, safety limiter, reverb and gain; up to eight at once, and the same
  one twice if you like. It works on your voice first, before the rest of TX
  Audio. Its own window shows the chain from mic to transmitter across the
  top and the chosen effect's controls and meters below, nothing folded away.
  Each effect switches in and out without a click, and moving one does not
  interrupt the audio. On the EQ, drag the numbered points on the curve.
  Presets give ready-made voice chains, and the chain is saved in your TX
  profile. Switched off, it costs nothing. The effects come from Patch Prime.
- **TX Audio page no longer folds.** Every section is open on the page, in the
  order your audio passes through them; scroll to follow it.

### 0.16.2

- **SimpleExpander, a second mic expander** (Config > TX Audio > Mic expander).
  It turns the room noise between your words down gradually, by a ratio, to a
  limit you set, where the existing gate switches between full level and a
  fixed cut. Its threshold is on the same scale as the mic meter, it adds no
  delay, and it can be adjusted while you talk without dropping the audio.
  Choose either type; only one runs at a time. A live level reading for both
  shows what to set the threshold against.
- **Mon no longer goes silent between words.** With Mon on and the radio not
  transmitting, the mic was cut to silence after 1.5 seconds of quiet, which
  sounded like a gate that could not be turned off and hid the noise an
  expander is set against. Mon now plays what would go on the air. The old
  behaviour is a checkbox on the TX Audio page, "Silence Mon when the mic is
  idle". Transmitted audio was never affected.
- **TX Audio page in signal order.** The sections now follow the path your
  audio takes: mic expander, phase rotator, equalizer, leveler and ALC, CFC,
  speech processor.

### 0.16.1

- **Signal analyser** (Tools > Signal Analyser; touch: ☰ > Station > Signal).
  Shows how good an SSB or AM signal is: the one you are listening to, or your
  own while you transmit, as RX1 hears it. An envelope scope, the spectrum
  round the dial with the channel shaded, and readings marked green to red
  with a line on what each means and what to change: peaks and density for
  SSB; modulation depth, loudness (target 40 to 55%) and carrier for AM;
  bandwidth, tone and splatter for both. It only listens, and needs the TCI
  server on. An external amplifier comes after the point it measures. On a
  received signal the readings are a guide: it says so when a signal is too
  weak or too noisy to measure, and it leaves out very short spikes of static.
- **Broadcast-style AM no longer clips.** The option used to hard-clip the
  audio at its Positive and Negative peak settings, so audio set up for SSB
  was too hot for AM and splattered. A limiter now turns the audio down just
  ahead of any peak that would pass either setting. Audio levelled for SSB
  needs no change for AM; it is about 1.5 dB less loud than the clipped
  signal was, and clean. Plain AM and SSB are unchanged.

### 0.16.0

- **A2 and B2 on radios with only two receivers.** On a Brick 3 and other
  Protocol 2 radios with two receivers, A2 and B2 now work too, each inside the
  span its panadapter already shows. They have their own mode, filter, noise
  settings, AGC and volume, and either can transmit. They can't leave that
  span: tuning stops at its edge, and if A1 (or B1) or a drag moves the span
  away, the slice keeps its frequency, goes silent and reads "out of span"
  until the span covers it again. They hear the same antenna as their
  panadapter's first slice, so they have no ANT button. In 0.15.3 these radios
  had one slice per panadapter. Not yet tried on a real Brick 3: the shared
  span was tested on an ANAN-7000DLE made to run that way.
- **RX2 opens on its own.** On every Protocol 2 radio, clicking RX2 turns on
  B1 only. A2 and B2 are optional second slices and come and go in any order:
  B2 needs B1, turning RX2 off takes B2 with it, and B1 comes off after B2.
  Before, slices came on in a fixed order (A2, B1, B2) and went off in reverse.
- **Pan** sets RX1's slices against RX2's, or A1 against A2 while RX2 is off.
- **On the G2 panel and the Ulanzi Dial** the B controls act on A2 wherever
  A2 exists, on two-receiver radios too.
- **TCI's second receiver** (`vfo:1,0`) is B1, on RX2's panadapter, on every
  radio. On radios with receivers to spare it used to be A2.
- **Help** has a new section, ADC assignments, under Two receivers and split:
  which input each slice listens on, for those coming from Thetis's grid.
- **Fixed:** on radios with one slice per panadapter, Swap RX1 ⇄ RX2 pans
  (RX2's right-click) sent A1 to the wrong frequency, and B1's input button
  didn't show. Both act on B1 now.
- **After updating,** on radios with receivers to spare: an RX2 that was on
  comes back as B1 on RX2's panadapter, at the frequency A2 had, and A2 starts
  with the AGC and noise settings B1 had. Settings are kept by position, so
  set them again once.

### 0.15.3

- **RX2 works again on radios with only two receivers.** Since 0.15.0, RX2
  sat on the third receiver, which a Brick 3 (and other radios with two
  receivers) doesn't have: RX2's panadapter opened but stayed empty and
  silent. On those radios RX1 and RX2 now get one slice each, A1 and B1, as
  before 0.15.0.

### 0.15.2

- **No echo of your own voice after unkeying on another slice.** With
  PureSignal on and transmit on A2, B1 or B2, the last syllables of the
  transmission played back after unkey. Every receiver is now paused and
  cleared while you transmit, as it already was with PureSignal off.

### 0.15.1

- **CAT and TCI follow the transmitting slice.** With transmit on A2, B1 or
  B2, CAT and TCI programs now see split, with VFO B (TCI `vfo:0,1`,
  `tx_frequency`) on that slice's frequency. Amplifiers and tuners that follow
  the TX frequency over TCI or CAT now track it; before, they stayed on A1.
- The active slice's badge turns blue again when transmit moves to another
  slice.

### 0.15.0

- **Each receiver is its own:** RX1 and RX2 keep their own mode, filter, noise
  blanker and reduction, ANF and AGC. Before, they shared the filter and the
  noise and AGC settings. Squelch, RX Lev, RX EQ and the AM/FM options stay
  shared.
- **Two slices per receiver:** A1 and A2 on RX1's panadapter, B1 and B2 on
  RX2's. Add one from + in the touch drawer or the panadapter's right-click;
  they come on in order (A2, B1, B2). Each slice's small display shows its
  filter, NB/NR and AGC; click it to give that slice the controls. The old
  "slice B on RX1's panadapter" is now slice A2, and RX2 always has its own
  panadapter.
- **Per-slice mute:** click A1, A2, B1 or B2 beside the volume sliders.
- **PS CAL and 2-TONE** centre the transmitting slice and zoom to fit the tones,
  then put the display back.
- **With CTUN off the dial is always centred;** Center applies only with CTUN on
  and its slider is greyed out otherwise.

### 0.14.0

- **Ulanzi Dial (Mac):** a Ulanzi Dial (D100H, Bluetooth) works as a tuning knob
  and eight buttons, whichever window is in front. Turn it on in Config >
  Hardware. See Ulanzi Dial below.
- **Take over:** taking a radio over from another computer running SimpleHPSDR
  now makes that one let go. Before, both kept controlling the radio and its
  relays chattered. If the other program keeps running, the take-over is refused.
- **NNR noise reduction is faster,** by about a fifth on a Raspberry Pi and more
  than a third on Apple silicon, with the same sound.
- **Raspberry Pi:** the close-up's High resolution starts off, and Help has a
  section on keeping the load down (use NR2, not NNR).
- **Fixed:** with RX2 on and CTUN off, RX2's panadapter could not be dragged.
- **Updating tunes the signal processing once more** on the first start (a
  minute or two on a fast computer), except on a Raspberry Pi.

### 0.13.1

- **Raspberry Pi:** the first start no longer spends an hour or more tuning
  the signal processing; the package brings the tuning ready-made.
- **First start:** if you quit while it is tuning, it carries on from where it
  stopped next time (on Windows it starts again).

### 0.13.0

- **Two receivers:** RX1 and RX2 buttons beside the frequency pick the receiver
  the controls act on. RX2 opens its own panadapter, with a small VFO on each
  and a drag bar between them to share the room.
- **Pan slider:** with two receivers on, Pan under the two volume sliders puts
  them in different ears. It works on the computer's sound output.
- **48 memories:** Mem has three tabs, A, B and C, of 16 each. The memories you
  already have are in A.
- **Side panel width:** drag the panel's left edge to make it wider or
  narrower; double-click for the standard width.
- **Spectrum fill:** the area under the spectrum line takes its colour and
  strength from Config > Colors, solid or as a gradient into a second colour,
  with its own strength, between two heights you pick.
- **Spectrum grid:** its colour and strength are in Config > Colors, and the dB
  lines get finer when you zoom in.
- **Filter shading:** the band over the receive filter on the spectrum,
  waterfall and filter close-up takes its colour and strength from Config > Colors.
- **Filter close-up:** a line follows the mouse, with a flag showing the audio
  frequency.
- **Touch layout:** a View button for the desktop layout and the mini window,
  RX2 from the spectrum's menu, a keypad on the small VFOs, a volume slider for
  each receiver with Pan, and a DRV button that opens a larger drive slider.
- **A receiver on the Rx2 jack can transmit.**
- **Windows** comes as an installer only; there is no zip.
- **Fixed:** frequency markers went missing when a zoomed display was dragged
  to one side; a slice added on RX1's panadapter could come up silent; Mute ran
  past the edge of the side panel.

### 0.12

- **Two arrangements of the main window:** controls above and below the
  panadapter, or in a panel at its side. The view button steps between them.
- **Controls grouped by what they do,** and buttons show what they hide: a
  corner mark for a right-click, ▾ for a list.
- **Amp button:** Drive and Tune stop at the maximums you set for your
  amplifier, and it can switch an RF2K-S or one of the radio's outputs so the
  amplifier is in or out of line.
- **Drive is remembered for each mode** as well as each band.
- **Floor lift** in the Display popup raises the noise floor off the waterfall.
- **Slice B on the Rx2 jack,** with its own attenuator.
- **Automatic CW ID,** mixed into your voice transmissions.
- **6 m LNA button** on an ANAN G2.
- **A larger frequency readout at the pointer.**
- **Fixed in 0.12.1:** a crash when dragging the display with a manual notch
  on, a slow quit with an amplifier or logging program connected, and
  PureSignal going back to "Internal coupler" by itself.

### 0.11

- **Back to receive much sooner after you unkey,** with shorter timing
  defaults.
- **VOX delay is its own setting.**
- **PureSignal remembers its correction for each band,** and keeps adjusting
  from your voice. It stands still in CW.
- **Smoother audio while dragging the panadapter** with CTUN on.
- **Separate A and B volume sliders** while slice B is on (0.11.1).
- **Fixed:** mic gain changed with the mode; the Hermes-Lite 2 antenna analyser
  refused to sweep with the IO board; with CTUN on and zoomed in, the display
  slid when you clicked a frequency (0.11.1).

Each release's full notes are on the
[Releases](https://github.com/kingsqueak/SimpleHPSDR/releases) page.

## Install

Download a package from [Releases](https://github.com/kingsqueak/SimpleHPSDR/releases).

**macOS 14 or later:** open the DMG and drag SimpleHPSDR to Applications. The app
isn't signed by Apple, so the first time, run:

```sh
xattr -dr com.apple.quarantine /Applications/SimpleHPSDR.app
```

**Linux (x86-64 and arm64):**

```sh
sudo apt install ./simplehpsdr_*.deb        # Ubuntu 26.04, Debian
sudo dnf install ./simplehpsdr-*.rpm        # Fedora
sudo pacman -U ./simplehpsdr-*.pkg.tar.zst  # Arch
```

**Raspberry Pi OS Trixie or Bookworm (and Debian 13 or 12):** use the 64-bit
Raspberry Pi OS on a Pi 4 or Pi 5 (or a CM4 / CM5); the 32-bit edition can't run it. Download the `arm64` .deb from the
latest release (on a PC with x86-64 Debian 13, the `amd64` one), then in a terminal:

```sh
cd ~/Downloads
sudo apt update
sudo apt install ./simplehpsdr_*_arm64.deb
```

apt fetches anything else it needs. SimpleHPSDR is then in the applications menu
(or run `simplehpsdr`). To update, install the new .deb the same way; to
remove it, `sudo apt remove simplehpsdr`. Each release's debs are installed and
started on Debian 13 in CI. The first-start tuning below takes much longer on a
Pi than on a desktop computer, so leave it running.

**Windows 10 or 11 (x64), preview:** run `SimpleHPSDR-<version>-win-x64-setup.exe`.
It installs for you alone, with no administrator password, and adds SimpleHPSDR to
the Start menu and to Settings > Apps for uninstalling; for a new version, run its
setup. The .NET and Visual C++ runtimes are included. Settings are kept in
`%LOCALAPPDATA%\SimpleHPSDR`, so they carry over to new versions and stay if you
uninstall. The app isn't signed, so SmartScreen warns the first time:
choose More info, then Run anyway. If Windows Firewall asks about
`StationEngine.exe`, or asks to let it change your device, say yes, or the radio
won't be found. The rule is SimpleHPSDR's own, so Zeus on the same computer keeps
its rule. The radio picker's Network help button gives the command to add it by
hand, and if the picker finds nothing, it offers to add the rule again when none
exists.
To use ASIO, install your audio interface's driver, then pick ASIO under
Config > Audio. The driver must be able to run at 48 kHz. Fewer people use the
Windows build than the others, so please report what you find.

On macOS, allow SimpleHPSDR when it asks to find devices on your local network.

The first start takes a while. The signal processing is measured and tuned for your
computer, which takes around 8 minutes on a fast machine and longer on an older one.
A window shows the progress. Leave the app open until it finishes; this only happens
again after some updates. If you do quit, it carries on from where it stopped next
time (on Windows it starts again). A Raspberry Pi skips all this: its package brings
the tuning ready-made. SimpleHPSDR needs nothing from Zeus; everything it uses is in
the package.

Then choose your radio. Several radios report the same ID, so pick your model in
the radio picker or in Config > Radio. It sets the S-meter calibration and the PA
and PureSignal defaults.

## Small touch screens

On a screen narrower than 1080 pixels, such as the 1024x600 front panel of
some radios, SimpleHPSDR switches to a layout with large buttons and opens
full screen. The View button beside ☰ goes to the desktop layout or the mini
window, and the desktop view button's right-click menu comes back to it.
Config > Radio > Layout picks Automatic, Desktop, Touch or Retro;
`simplehpsdr --touch` or `--desktop` overrides it for one run. Everything in
it works with a mouse as well as a finger, and a long press does what a
right-click does.

![The touch layout](docs/touch.png)

To start it when a Raspberry Pi desktop logs in, create
`~/.config/autostart/simplehpsdr.desktop`:

```ini
[Desktop Entry]
Type=Application
Name=SimpleHPSDR
Exec=simplehpsdr
```

(Raspberry Pi OS also runs `~/.config/labwc/autostart`; a line `simplehpsdr &`
there does the same.) The touch layout has been tried with a mouse so far, and
the autostart steps aren't tested on a Pi yet; reports from touch-screen users
are welcome.

**Keeping the load down on a Pi.** When a Pi runs short of processor, the receive
audio clicks. Use NR2 for noise reduction, not NNR: on a Pi 5 at 192 kHz the
receiver's signal processing took about half of one core with NNR and about a
seventh with NR2. Leave the close-up's High resolution off (it starts off on a Pi).

**On an ANAN G2's own Pi** (CM4 or CM5, with its built-in screen and front
panel), SimpleHPSDR runs beside the G2's p2app: see [docs/g2-pi.md](docs/g2-pi.md).

## Retro front panel

A third layout draws a front panel in the style of a 1990s HF transceiver,
and you run the radio from it: turn the knobs with the mouse wheel or by
dragging, click the keys. It is a skin only. Each knob and key works a
setting SimpleHPSDR already has (AF is the volume, RF the AGC threshold, the
SSB slope knobs the filter edges, REC/SEND is MOX), so nothing changes when
you switch back. Hover over a control for what it does; a few that have no
counterpart in SimpleHPSDR say "not connected".

![The retro front panel on 40 m, with the panadapter on its monitor](docs/retro.png)

Choose it from the view button's right-click menu, the touch layout's View
button, or Config > Radio > Layout; `simplehpsdr --retro` opens it for one
run. Right-click the panel to go back to the desktop or touch layout. The
panel keeps its shape and grows with the window, so a larger window makes
the lettering easier to read. SCOPE, under the display, shows or hides
RX1's panadapter on the monitor above the panel. Help > Retro front panel
lists every control.

## Ulanzi Dial (Mac)

A Ulanzi Dial (D100H, Bluetooth) works as a tuning knob and eight buttons, whichever
window is in front. Pair it with the Mac, tick "Use the dial" in Config > Hardware,
and allow SimpleHPSDR under Input Monitoring and Accessibility when macOS asks.
Ulanzi's own app is not needed. While SimpleHPSDR runs, the dial stops changing the
Mac's volume, sending media keys, typing and clicking; quit and it is its old self.

The three top buttons choose what a turn does: tune, volume or zoom. Pressing the
dial in while turning tunes ten steps at a time, a press mutes, and the side buttons
step the band and the mode. A careful turn tunes one step a click; a faster one
several; a spin glides on like a flick of the panadapter. Every control can be given
another job in Config, from the same list as the ANAN G2's front panel.

## Build

Requires the .NET 10 SDK.

```sh
git clone --recurse-submodules https://github.com/kingsqueak/SimpleHPSDR.git
cd SimpleHPSDR
scripts/build-engine.sh          # publishes the engine to artifacts/engine/<rid>
dotnet run --project src/SimpleHPSDR
```

`scripts/make-dmg.sh`, `scripts/make-linux.sh` and `scripts/make-windows.sh` build the packages; CI turns the Windows folder into an installer with `scripts/windows-installer.iss` (Inno Setup 6). Set
`SIMPLEHPSDR_ENGINE` to use an engine binary elsewhere.

The `external/station-engine` submodule follows
[kingsqueak/station-engine](https://github.com/kingsqueak/station-engine), a
permanent fork of the Zeus SDR project's Station Engine 2.0.68, tagged like
`v2.0.68-simplehpsdr.18`. It goes its own way: since `.18` it uses SimpleHPSDR's
names throughout (its projects, settings variables, files and native libraries),
so anything wanted from later Zeus releases, such as a new radio, is ported by
hand. Everything SimpleHPSDR doesn't use that served Zeus's web app, Zeus Link or
online services has been taken out (see `docs/engine-capabilities.md`). The
fork's own `Native libraries` workflow builds its miniaudio, RADE and ASIO
libraries for Linux and Windows, and WDSP for every packaged platform. Its changes also add
ADC dither and randomizer for the ANAN-7000DLE and 8000DLE
([#15](https://github.com/Zeus-SDR/station-engine/pull/15)), the G2 front-panel
CAT port ([#16](https://github.com/Zeus-SDR/station-engine/pull/16)), transverters
that work without Zeus's web app, and a data folder and firewall rule of the
engine's own (`STATION_ENGINE_DATA_DIR`, `STATION_ENGINE_FIREWALL_RULE`), so it
shares nothing with an installed Zeus.

Building the Mac app (`scripts/make-dmg.sh`) also compiles the dial's helper,
`tools/dial-helper/dial-helper.swift`, which needs Xcode's command line tools. For
a development run, build it once:
`swiftc -O tools/dial-helper/dial-helper.swift -o tools/dial-helper/dial-helper`.

## Firewalls

The radio uses UDP only, on radio ports 1024 to 1044 in both directions. This
computer's port is 1025 with Protocol 2 and random with Protocol 1, so allow the
`StationEngine` program rather than one port where your firewall can do that.

## Where things live

Settings, the engine's own database (separate from Zeus's) and `engine.log` are
in the app data folder, with the log from the previous start as `engine.previous.log`
and the engine's detailed log in `logs/simplehpsdr-app.log`:

- macOS: `~/Library/Application Support/SimpleHPSDR`
- Linux: `~/.local/share/SimpleHPSDR`
- Windows: `%LOCALAPPDATA%\SimpleHPSDR`

The engine's own files are there too: `wdspWisdom01`, the tuning file from that
first start, the LAN certificate and any noise reduction model you add. Nothing goes
to Zeus's folder. Versions before 0.7.2 kept the tuning file and models in a `Zeus`
folder beside that one; SimpleHPSDR copies them over once and leaves the old folder
alone.

## Credits

SimpleHPSDR stands on Station Engine, the radio and DSP engine from the Zeus SDR
project, whose principal developers are Douglas J. Cerrato, KB2UKA, and Christian
Suarez, N9WAR. WDSP is by Warren Pratt, NR0V. The firmware loader follows TAPR's
HPSDRProgrammer and deskHPSDR by Heiko Amft, DL1BZ.
DRM decoding is by DecDRM (GPL-2.0-or-later), through SimpleDream's bridge
(https://github.com/kingsqueak/SimpleDream), with FDK-AAC (Fraunhofer's licence),
Opus and libxaac; their licences are in the packages' drm-licenses folder.
The DeepCW CW decoder model is by e04 (https://github.com/e04/deepcw-engine, MIT
License), run with Microsoft's ONNX Runtime (MIT License).

## License

GPL-3.0-or-later. Station Engine, which the app runs and links, is conveyed
as a whole under GPL-3.0-or-later (most of its files are GPL-2.0-or-later);
the Windows package's engine includes the ASIO bridge and is GPL-3.0-only.
Every package carries the licence texts, the engine's and its libraries'
included, in a `licenses` folder: `/usr/share/doc/simplehpsdr/licenses` on
Linux, `Contents/Resources/licenses` inside the Mac app, and in the program
folder on Windows.
