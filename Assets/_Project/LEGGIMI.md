# Rise Of The Boxes

## Provare il gioco

1. Apri `Assets/_Project/Scenes/MonolithScene`.
2. Premi Play: si apre il menu. La prima volta **Gioca** porta al tutorial, poi direttamente alla partita.
3. In partita la sfera parte quando lo decidi tu. A e D girano, Spazio o il clic sinistro la lanciano nella colonna davanti a te. Premendo di nuovo mentre cade, accelera e resta in quella colonna. Esc o P mettono in pausa, R ricomincia dopo la fine. Con il gamepad: levetta sinistra, tasto in basso (A su Xbox) e Start per la pausa.
4. Nelle pagine si usano il mouse, le frecce con Invio o Spazio, oppure il gamepad. Esc (tasto a destra sul gamepad) torna indietro.
5. Con le dita: scorri a destra o a sinistra e la torre segue il dito, scorri verso il basso per lanciare la sfera e di nuovo per farla accelerare, tocca il segno in alto a destra per la pausa.

Per giocare subito, senza menu e tutorial, disattiva l'oggetto `Screens` in `--- INTERFACE`.

## Dove si trovano le cose

| Cartella di `Assets/_Project` | Contenuto |
|---|---|
| `Scenes` | `MonolithScene`, l'unica scena del gioco e della build |
| `Art` | caratteri, materiali, modelli, tavolozze, shader, immagini |
| `Audio` | suoni |
| `Prefabs` | cubo e sfera |
| `ScriptableObjects` | elenchi di colori, cubi e sfere in gioco |
| `Settings` | comandi, resa grafica, volumi di post-produzione |
| `UI` | pagine e HUD in UI Toolkit |
| `Scripts` | `Core`, `Blobs`, `Bullets`, `Grids`: regole. `Monolith`: aspetto. `Screens`: pagine, HUD, gesti e adattamento allo schermo. `Editor`: importazione dei modelli |

Fuori da `_Project` restano solo le librerie usate dal gioco: DOTween in `Plugins` (le sue impostazioni sono in `Resources`) e `ServiceLocator` in `ThirdParty`.

## Una sola scena

Menu, tutorial, pausa, impostazioni e fine partita sono pagine sopra la stessa torre. `MonolithScreens` decide quale si vede e quando il gioco aspetta. Ogni nuova partita ricarica la scena: la foschia copre il passaggio.

| Gruppo nella scena | Contenuto |
|---|---|
| `--- MANAGERS` | regole: partita, griglia, cubi, sfere |
| `--- INTERFACE` | adattamento allo schermo (`Layout`), gesti (`Touch`), HUD, pagine, suoni |
| `--- PRESENTATION` | avvisi di pericolo, schegge, segni di mira, punteggio |
| `--- ENVIRONMENT` | pavimento, torre, valle, sfondo |

## Computer, telefono, console

`ScreenLayout` (oggetto `Layout`) sceglie la disposizione dalla forma dello schermo e dal dispositivo, e la cambia anche mentre si gioca:

| Disposizione | Quando |
|---|---|
| Larga | computer, console, tablet in orizzontale |
| Alta | telefono e tablet in verticale |
| Bassa | telefono in orizzontale |

I margini tengono conto della tacca e degli angoli arrotondati. Gli stili della disposizione larga sono in `UI/MonolithScreens.uss` e `UI/MonolithHud.uss`; ciò che cambia su telefono, tablet e televisore è in `UI/MonolithOtherScreens.uss`.

Per vedere le altre disposizioni nell'Editor:

- **Senza telefono:** **Window > General > Device Simulator**, scegli un telefono e premi Play. Il mouse fa da dito.
- **Con un iPhone:** app Unity Remote 5, cavo USB e iTunes installato sul PC. In **Project Settings > Editor > Unity Remote** scegli il telefono, dai alla vista Game una risoluzione verticale (per esempio 1170 x 2532) e premi Play. L'immagine è compressa: serve per provare gesti e disposizione, non fluidità e qualità. Lo spazio della tacca è stimato, perché l'app non lo comunica.
- **Televisore:** campo `Preview` dell'oggetto `Layout`, valore **Console**. Rimettilo su **Automatico** alla fine.

## Regolare il gioco

| Che cosa | Dove |
|---|---|
| Colori, luce, foschia, avvisi | `Art/Palettes/Palette_Valle` |
| Esposizione, bagliore, saturazione | `Settings/Volume_Valle` |
| Bordi scuri quando la torre è quasi piena | `Settings/Volume_Pericolo` |
| Colori in gioco | `ScriptableObjects/MonolithColoredMaterialListSO`: oggi tre, gli altri tre materiali sono già pronti in `Art/Materials` |
| Punti per gruppo e per riga | componente `ScoreKeeper`, nella scena |
| Pagine: testi fissi, disposizione, stile | `UI/MonolithScreens.uxml` e `UI/MonolithScreens.uss`; caratteri e colori di base in `UI/MonolithTheme.tss` |
| Punteggio, sfere, altezza della torre | `UI/MonolithHud.uxml` e `UI/MonolithHud.uss` |
| Quanto la torre segue il dito | componente `TouchControls`, oggetto `Touch` |
| Testi del tutorial e della fine partita | `Scripts/Screens/ScreenTexts.cs` |
| Suoni | file in `Audio`, assegnati al componente `MonolithSounds`, nella scena |
| Tasti e gamepad | `Settings/GameControls.inputactions` (doppio clic per aprirlo) |
| Attesa prima di poter lanciare di nuovo, velocità della sfera accelerata | componente `BulletManager`, nella scena |
| Schegge, segni di mira | componenti `ImpactDirector` e `MonolithDirector`, nella scena |

`GameControls.cs` lo scrive Unity da solo a partire da `GameControls.inputactions`: non va modificato a mano.

## Dati salvati

Record, volumi, qualità grafica e tutorial già visto si salvano in `PlayerPrefs`. Per rivedere il gioco come la prima volta: **Edit > Clear All PlayerPrefs** (cancella anche il record).

## Requisiti

URP con DirectX 11, Vulkan o Metal (shader model 4.5). Non funziona in WebGL 2.

I suoni sono sintetizzati, senza registrazioni di altri autori. Caratteri: Jost e Marcellus, licenza SIL Open Font License 1.1 (`Art/Fonts/OFL.txt`).
