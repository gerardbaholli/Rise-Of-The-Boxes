# The Forgotten Monolith

Il nuovo aspetto di Rise Of The Boxes, in una scena a parte. La scena legge il gioco e lo mostra. L'unica cosa che gli chiede è di aspettare la fine dell'animazione quando si rompono dei cubi. `SampleScene` non è stata modificata.

## Provarla

1. Apri `Assets/_Project/Scenes/MonolithScene`.
2. Premi Play: si apre il menu. La prima volta **Gioca** porta al tutorial, poi direttamente alla partita.
3. In partita la sfera parte da sola. A e D girano, Spazio fa scendere in fretta la sfera nella colonna scelta, Esc o P mettono in pausa, R ricomincia dopo la fine. Con il gamepad: levetta sinistra, tasto in basso (A su Xbox) e Start per la pausa.
4. Nelle pagine si usano il mouse, le frecce con Invio o Spazio, oppure il gamepad. Esc (tasto a destra sul gamepad) torna indietro.

Per giocare subito, senza menu e tutorial, disattiva l'oggetto `Screens` in `--- INTERFACE`.

La scena non è nella lista di build: per una build va aggiunta a mano.

## Regolarla

| Che cosa | Dove |
|---|---|
| Colori, luce, foschia, avvisi | `Art/Monolith/Palettes/Palette_Valle` |
| Esposizione, bagliore, saturazione | `Art/Monolith/Settings/Volume_Valle` |
| Bordi scuri quando la torre è quasi piena | `Art/Monolith/Settings/Volume_Pericolo` |
| Colori in gioco | `ScriptableObjects/Monolith/MonolithColoredMaterialListSO`: oggi tre, gli altri tre materiali sono già pronti in `Art/Monolith/Materials` |
| Punti per gruppo e per riga | componente `ScoreKeeper`, nella scena |
| Pagine: testi fissi, disposizione, stile | `UI/MonolithScreens.uxml` e `UI/MonolithScreens.uss`; caratteri e colori di base in `UI/MonolithTheme.tss` |
| Testi del tutorial e della fine partita | `Scripts/Screens/ScreenTexts.cs` |
| Suoni | file in `Audio`, assegnati al componente `MonolithSounds`, nella scena |
| Tasti e gamepad | `Settings/GameControls.inputactions` (doppio clic per aprirlo) |
| Attesa tra una sfera e l'altra, velocità con Spazio | componente `BulletManager`, nella scena |
| Schegge, segni di mira | componenti `ImpactDirector` e `MonolithDirector`, nella scena |

## Script del gioco modificati

Valgono anche per `SampleScene`.

- `GameManager`: l'intervallo di aggiornamento della colonna attiva si può regolare (resta 0,1 s; la scena nuova usa 0) e si può leggere il tempo del passo. Nell'Editor, R funziona anche se la scena non è nella lista di build.
- Lancio automatico: `BulletManager` lancia da solo, `GameManager.HoldProgress` ferma sfere e righe durante le animazioni.
- `BaseBullet` e `ColoredBullet`: una colonna più alta della sfera la ferma; su una colonna piena il colore giusto rompe il cubo in cima.
- Comandi: il gioco usa il pacchetto Input System. `GameInput` legge i comandi per `CameraController`, `BulletManager` e `GameManager`. `GameControls.cs` lo scrive Unity da solo: non va modificato a mano.
- `BlobManager`: si può leggere quanto manca alla prossima riga e si può riempire la torre con colonne di altezza scelta (serve al menu e al tutorial).
- Schermate: `GameManager` e `BulletManager` si possono fermare senza fermare il tempo (`AreStepsHeld`, `IsLaunchHeld`). Con una pagina aperta, `GameInput` blocca rotazione e caduta veloce. In `SampleScene` non cambia nulla.
- `BulletManager`: con la lista `previewColorList` il colore della sfera si estrae prima del lancio, così l'HUD mostra anche la prossima. Senza lista si estrae al lancio, come oggi.

## Schermate

Menu, pausa, impostazioni, fine partita e tutorial sono fatti con UI Toolkit; l'HUD della partita resta in uGUI. `MonolithScreens` decide quale pagina si vede e quando il gioco aspetta. Ogni nuova partita ricarica la scena: la foschia copre il passaggio.

Volumi, qualità grafica e tutorial già visto si salvano in `PlayerPrefs` (chiavi `rotb.*`), accanto al record. Per rivedere il gioco come la prima volta: **Edit > Clear All PlayerPrefs** (cancella anche il record).

I suoni sono sintetizzati, senza registrazioni di altri autori.

## Ricostruirla

Il menu **Rise Of The Boxes > Ricostruisci scena Monolith** rifà la scena partendo da `SampleScene` e riscrive tavolozza, materiali, prefab, caratteri e profili di resa. **Le modifiche fatte a mano su questi file si perdono**: il menu chiede conferma prima di cominciare. Per renderle stabili, cambia i numeri in `Scripts/Editor/MonolithLook.cs`. Se la ricostruzione si interrompe, resta la scena di prima.

**Controlla scena Monolith** cerca problemi e non modifica nulla.

## Requisiti

URP con DirectX 11, Vulkan o Metal (shader model 4.5). Non funziona in WebGL 2.

## Tornare indietro

Elimina le cartelle `Monolith` in `Art`, `Prefabs`, `ScriptableObjects` e `Scripts`, le cartelle `UI`, `Audio` e `Scripts/Screens`, i file `Monolith*` in `Scripts/Editor`, `Scenes/MonolithScene` e, se non usi TextMesh Pro altrove, `Assets/TextMesh Pro`. Poi ripristina da git gli script del gioco. Per togliere anche il nuovo sistema di comandi, ripristina pure `Packages` e `ProjectSettings/ProjectSettings.asset` ed elimina `GameControls` e `GameInput`.

Caratteri: Jost e Marcellus, licenza SIL Open Font License 1.1 (`Art/Monolith/Fonts/OFL.txt`).
