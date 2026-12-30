using System;
using Services;
using UnityEngine;

namespace RiseOfTheBoxes.Monolith
{
    /// <summary>
    /// Stone, wood and glass: one short sound for each thing that happens, wind and slow notes for the music. It only listens to the game.
    /// Two sources for two volumes, the ones in the settings.
    /// </summary>
    [DefaultExecutionOrder(59)]
    [DisallowMultipleComponent]
    public sealed class MonolithSounds : MonoBehaviour
    {
        private const float DangerInterval = 1.9f;
        private const float EffectsGain = 0.9f;
        private const float MusicGain = 0.8f;
        private const float FifthPitch = 1.5f;
        private const float FifthDelay = 0.8f;

        [Header("Uscite")]
        [Tooltip("Gli effetti del gioco e dei comandi.")]
        [SerializeField] private AudioSource effects;
        [Tooltip("Il vento, sempre in sottofondo.")]
        [SerializeField] private AudioSource wind;
        [Tooltip("Le note lente della musica.")]
        [SerializeField] private AudioSource notes;
        [Tooltip("La quinta che a volte le accompagna.")]
        [SerializeField] private AudioSource fifths;

        [Header("Suoni")]
        [SerializeField] private AudioClip launch;
        [SerializeField] private AudioClip column;
        [SerializeField] private AudioClip stack;
        [SerializeField] private AudioClip floor;
        [Tooltip("Uno per ogni lunghezza della catena, da 1 a 8 cubi e oltre.")]
        [SerializeField] private AudioClip[] chains;
        [SerializeField] private AudioClip newRow;
        [SerializeField] private AudioClip danger;
        [SerializeField] private AudioClip over;
        [SerializeField] private AudioClip command;
        [SerializeField] private AudioClip[] musicNotes;

        private GameManager gameManager;
        private BulletManager bulletManager;
        private BlobManager blobManager;
        private ImpactDirector impacts;
        private MonolithScreens screens;
        private float timeToNote = 1f;
        private float timeToDanger;

        private void Start()
        {
            screens = MonolithScreens.Active;
            impacts = ImpactDirector.Active;

            if (screens != null)
            {
                screens.CommandGiven += Screens_CommandGiven;
                screens.VolumeChanged += Screens_VolumeChanged;
            }

            if (impacts != null)
                impacts.Resolved += Impacts_Resolved;

            if (ServiceLocator.IsRegistered<GameManager>() && ServiceLocator.IsRegistered<BulletManager>() && ServiceLocator.IsRegistered<BlobManager>())
            {
                gameManager = ServiceLocator.Get<GameManager>();
                bulletManager = ServiceLocator.Get<BulletManager>();
                blobManager = ServiceLocator.Get<BlobManager>();
                gameManager.OnActiveColumnChanged += GameManager_OnActiveColumnChanged;
                gameManager.OnGameOver += GameManager_OnGameOver;
                bulletManager.OnBulletSpawned += BulletManager_OnBulletSpawned;
                blobManager.OnSpawnNewRow += BlobManager_OnSpawnNewRow;
            }

            SetVolumes();
            wind.Play();
        }

        private void OnDestroy()
        {
            if (screens is not null)
            {
                screens.CommandGiven -= Screens_CommandGiven;
                screens.VolumeChanged -= Screens_VolumeChanged;
            }

            if (impacts is not null)
                impacts.Resolved -= Impacts_Resolved;

            if (gameManager is null)
                return;

            gameManager.OnActiveColumnChanged -= GameManager_OnActiveColumnChanged;
            gameManager.OnGameOver -= GameManager_OnGameOver;
            bulletManager.OnBulletSpawned -= BulletManager_OnBulletSpawned;
            blobManager.OnSpawnNewRow -= BlobManager_OnSpawnNewRow;
        }

        private void Update()
        {
            timeToNote -= Time.unscaledDeltaTime;

            if (timeToNote <= 0f)
            {
                timeToNote = UnityEngine.Random.Range(3.6f, 7.4f);
                PlayNote();
            }

            MonolithDirector director = MonolithDirector.Active;
            bool isInDanger = director != null && director.DangerLevel == 2 && !director.IsOver && Time.timeScale > 0f && (screens == null || screens.IsPlaying);
            timeToDanger = isInDanger ? timeToDanger - Time.deltaTime : 0f;

            if (isInDanger && timeToDanger <= 0f)
            {
                timeToDanger = DangerInterval;
                effects.PlayOneShot(danger);
            }
        }

        private void PlayNote()
        {
            AudioClip note = musicNotes[UnityEngine.Random.Range(0, musicNotes.Length)];
            notes.PlayOneShot(note);

            if (UnityEngine.Random.value > 0.6f)
                return;

            fifths.clip = note;
            fifths.pitch = FifthPitch;
            fifths.PlayDelayed(FifthDelay);
        }

        /// <summary>The ear hears loudness, not amplitude: the square makes the two sliders feel even.</summary>
        private void SetVolumes()
        {
            float music = GamePreferences.MusicVolume * 0.01f;
            float sounds = GamePreferences.EffectsVolume * 0.01f;
            effects.volume = sounds * sounds * EffectsGain;
            wind.volume = music * music * MusicGain;
            notes.volume = wind.volume;
            fifths.volume = wind.volume * 0.55f;
        }

        private void Screens_CommandGiven() => effects.PlayOneShot(command);

        private void Screens_VolumeChanged(bool isEffects)
        {
            SetVolumes();

            // Something to judge the new volume by. The music is always there.
            if (isEffects)
                effects.PlayOneShot(column);
        }

        private void Impacts_Resolved(ImpactRecord record)
        {
            switch (record.Outcome)
            {
                case DropOutcome.Match:
                    effects.PlayOneShot(chains[Mathf.Clamp(record.BrokenCount, 1, chains.Length) - 1]);
                    break;
                case DropOutcome.Stack:
                    effects.PlayOneShot(stack);
                    break;
                case DropOutcome.Floor:
                    effects.PlayOneShot(floor);
                    break;
            }
        }

        private void GameManager_OnActiveColumnChanged(object sender, EventArgs e)
        {
            if (screens == null || screens.IsPlaying)
                effects.PlayOneShot(column);
        }

        private void GameManager_OnGameOver(object sender, EventArgs e) => effects.PlayOneShot(over);

        private void BulletManager_OnBulletSpawned(object sender, BaseBullet bullet) => effects.PlayOneShot(launch);

        private void BlobManager_OnSpawnNewRow(object sender, EventArgs e) => effects.PlayOneShot(newRow);
    }
}
