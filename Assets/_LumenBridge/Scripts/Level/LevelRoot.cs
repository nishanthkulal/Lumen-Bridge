using LumenBridge.Sleepwalker;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace LumenBridge.Level
{
    /// <summary>
    /// Scene root inside each additive level scene L01..L10 holding references to Nell, stars, bed, and metadata.
    /// </summary>
    public sealed class LevelRoot : MonoBehaviour
    {
        [SerializeField] private LevelDefinition definition;
        [SerializeField] private SleepwalkerMotor sleepwalker;
        [SerializeField] private Transform nellSpawnPoint;
        [SerializeField] private int nellFacing = 1;
        [SerializeField] private Bed bed;
        [SerializeField] private DreamStar[] stars;

        public LevelDefinition Definition => definition;
        public SleepwalkerMotor Sleepwalker => sleepwalker;
        public Transform NellSpawnPoint => nellSpawnPoint;
        public int NellFacing => nellFacing;
        public Bed Bed => bed;
        public DreamStar[] Stars => stars;

        public void Configure(LevelDefinition def, SleepwalkerMotor motor, Transform spawn, int facing, Bed goalBed, DreamStar[] dreamStars)
        {
            definition = def;
            sleepwalker = motor;
            nellSpawnPoint = spawn;
            nellFacing = facing;
            bed = goalBed;
            stars = dreamStars;
        }

        private void Awake()
        {
            if (sleepwalker == null) sleepwalker = GetComponentInChildren<SleepwalkerMotor>(true);
            if (bed == null) bed = GetComponentInChildren<Bed>(true);
            if (stars == null || stars.Length == 0) stars = GetComponentsInChildren<DreamStar>(true);

            EnsureTilemapCollidersReady();
        }

        private void EnsureTilemapCollidersReady()
        {
            CompositeCollider2D comp = GetComponentInChildren<CompositeCollider2D>(true);
            TilemapCollider2D tmCol = GetComponentInChildren<TilemapCollider2D>(true);
            if (comp != null && comp.pathCount == 0 && tmCol != null)
            {
                Tilemap tm = tmCol.GetComponent<Tilemap>();
                if (tm != null) tm.RefreshAllTiles();
                tmCol.ProcessTilemapChanges();
                comp.GenerateGeometry();
                Physics2D.SyncTransforms();
            }
        }
    }
}
