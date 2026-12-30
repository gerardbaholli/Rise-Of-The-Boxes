# The Forgotten Monolith

Il nuovo aspetto di Rise Of The Boxes, in una scena a parte. Le regole sono quelle di sempre: la scena legge il gioco e lo mostra, non decide nulla. `SampleScene` non è stata modificata.

## Provarla

1. Apri `Assets/_Project/Scenes/MonolithScene`.
2. Premi Play: A e D girano, Spazio lancia, R ricomincia dopo la fine.

La scena non è nella lista di build: per una build va aggiunta a mano.

## Regolarla

| Che cosa | Dove |
|---|---|
| Colori, luce, foschia, avvisi | `Art/Monolith/Palettes/Palette_Valle` |
| Esposizione, bagliore, saturazione | `Art/Monolith/Settings/Volume_Valle` |
| Bordi scuri quando la torre è quasi piena | `Art/Monolith/Settings/Volume_Pericolo` |
| Colori in gioco | `ScriptableObjects/Monolith/MonolithColoredMaterialListSO`: oggi tre, gli altri tre materiali sono già pronti in `Art/Monolith/Materials` |
| Punti per gruppo e per riga | componente `ScoreKeeper`, nella scena |
| Schegge, segni di mira | componenti `ImpactDirector` e `MonolithDirector`, nella scena |

## Script del gioco modificati

Solo aggiunte: con i nuovi campi lasciati come sono, il gioco si comporta come prima.

- `GameManager`: l'intervallo di aggiornamento della colonna attiva si può regolare (resta 0,1 s; la scena nuova usa 0) e si può leggere il tempo del passo. Nell'Editor, R funziona anche se la scena non è nella lista di build.
- `BlobManager`: si può leggere quanto manca alla prossima riga.
- `BulletManager`: con la lista `previewColorList` il colore della sfera si estrae prima del lancio, così l'HUD mostra anche la prossima. Senza lista si estrae al lancio, come oggi.

## Ricostruirla

Il menu **Rise Of The Boxes > Ricostruisci scena Monolith** rifà la scena partendo da `SampleScene` e riscrive tavolozza, materiali, prefab, caratteri e profili di resa. **Le modifiche fatte a mano su questi file si perdono**: il menu chiede conferma prima di cominciare. Per renderle stabili, cambia i numeri in `Scripts/Editor/MonolithLook.cs`. Se la ricostruzione si interrompe, resta la scena di prima.

**Controlla scena Monolith** cerca problemi e non modifica nulla.

## Requisiti

URP con DirectX 11, Vulkan o Metal (shader model 4.5). Non funziona in WebGL 2.

## Tornare indietro

Elimina le cartelle `Monolith` in `Art`, `Prefabs`, `ScriptableObjects` e `Scripts`, i file `Monolith*` in `Scripts/Editor`, `Scenes/MonolithScene` e, se non usi TextMesh Pro altrove, `Assets/TextMesh Pro`. Poi ripristina i tre script da git.

Caratteri: Jost e Marcellus, licenza SIL Open Font License 1.1 (`Art/Monolith/Fonts/OFL.txt`).
