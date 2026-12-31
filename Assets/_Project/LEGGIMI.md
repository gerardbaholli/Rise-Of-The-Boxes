# Rise Of The Boxes

## Provare il gioco

1. Apri `Assets/_Project/Scenes/MonolithScene`.
2. Premi Play: si apre il menu. La prima volta **Gioca** porta al tutorial, poi direttamente alla partita.
3. In partita la sfera parte da sola. A e D girano, Spazio fa scendere in fretta la sfera nella colonna scelta, Esc o P mettono in pausa, R ricomincia dopo la fine. Con il gamepad: levetta sinistra, tasto in basso (A su Xbox) e Start per la pausa.
4. Nelle pagine si usano il mouse, le frecce con Invio o Spazio, oppure il gamepad. Esc (tasto a destra sul gamepad) torna indietro.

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
| `UI` | pagine in UI Toolkit |
| `Scripts` | `Core`, `Blobs`, `Bullets`, `Grids`: regole. `Monolith`: aspetto. `Screens`: pagine. `Editor`: importazione dei modelli |

Fuori da `_Project` restano solo le librerie usate dal gioco: DOTween in `Plugins`, `ServiceLocator` in `ThirdParty`, e `TextMesh Pro`.

## Una sola scena

Menu, tutorial, pausa, impostazioni e fine partita sono pagine sopra la stessa torre. `MonolithScreens` decide quale si vede e quando il gioco aspetta. Ogni nuova partita ricarica la scena: la foschia copre il passaggio.

| Gruppo nella scena | Contenuto |
|---|---|
| `--- MANAGERS` | regole: partita, griglia, cubi, sfere |
| `--- INTERFACE` | HUD, pagine, suoni |
| `--- PRESENTATION` | avvisi di pericolo, schegge, segni di mira, punteggio |
| `--- ENVIRONMENT` | pavimento, torre, valle, sfondo |

## Regolare il gioco

| Che cosa | Dove |
|---|---|
| Colori, luce, foschia, avvisi | `Art/Palettes/Palette_Valle` |
| Esposizione, bagliore, saturazione | `Settings/Volume_Valle` |
| Bordi scuri quando la torre è quasi piena | `Settings/Volume_Pericolo` |
| Colori in gioco | `ScriptableObjects/MonolithColoredMaterialListSO`: oggi tre, gli altri tre materiali sono già pronti in `Art/Materials` |
| Punti per gruppo e per riga | componente `ScoreKeeper`, nella scena |
| Pagine: testi fissi, disposizione, stile | `UI/MonolithScreens.uxml` e `UI/MonolithScreens.uss`; caratteri e colori di base in `UI/MonolithTheme.tss` |
| Testi del tutorial e della fine partita | `Scripts/Screens/ScreenTexts.cs` |
| Suoni | file in `Audio`, assegnati al componente `MonolithSounds`, nella scena |
| Tasti e gamepad | `Settings/GameControls.inputactions` (doppio clic per aprirlo) |
| Attesa tra una sfera e l'altra, velocità con Spazio | componente `BulletManager`, nella scena |
| Schegge, segni di mira | componenti `ImpactDirector` e `MonolithDirector`, nella scena |

`GameControls.cs` lo scrive Unity da solo a partire da `GameControls.inputactions`: non va modificato a mano.

## Dati salvati

Record, volumi, qualità grafica e tutorial già visto si salvano in `PlayerPrefs`. Per rivedere il gioco come la prima volta: **Edit > Clear All PlayerPrefs** (cancella anche il record).

## Requisiti

URP con DirectX 11, Vulkan o Metal (shader model 4.5). Non funziona in WebGL 2.

I suoni sono sintetizzati, senza registrazioni di altri autori. Caratteri: Jost e Marcellus, licenza SIL Open Font License 1.1 (`Art/Fonts/OFL.txt`).
