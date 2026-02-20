using System.Collections.Generic;
using Microsoft.Xna.Framework;
using BlipBlopClone.Domain.Entities;
using BlipBlopClone.Domain.Factories;
using BlipBlopClone.Services.Diagnostics;

namespace BlipBlopClone.Domain.Systems;

public sealed class WaveManager
{
    private readonly Queue<WaveDefinition> _waves = new();
    private readonly EnemyFactory _enemyFactory;
    private float _countdown;

    public int CurrentWave { get; private set; }
    public int TotalWaves { get; private set; }
    public int RemainingWaves => _waves.Count;
    public bool HasWaves => _waves.Count > 0 || CurrentWave > 0;

    public WaveManager(EnemyFactory enemyFactory)
    {
        _enemyFactory = enemyFactory;
        _countdown = 2f;
    }

    public void LoadWaves(IEnumerable<WaveDefinition> definitions)
    {
        _waves.Clear();
        TotalWaves = 0;
        foreach (var def in definitions)
        {
            _waves.Enqueue(def);
            TotalWaves++;
        }
        CurrentWave = 0;
        _countdown = 2f;

        StructuredLog.Info("Gameplay", nameof(WaveManager), nameof(LoadWaves), "Waves loaded", new
        {
            totalWaves = TotalWaves
        });
    }

    public IEnumerable<Enemy> Update(GameTime gameTime, int activeEnemyCount)
    {
        var spawned = new List<Enemy>();
        if (activeEnemyCount > 0)
        {
            _countdown = 2f;
            return spawned;
        }

        if (_waves.Count == 0)
        {
            _countdown = 0f;
            return spawned;
        }

        _countdown -= (float)gameTime.ElapsedGameTime.TotalSeconds;
        if (_countdown > 0f)
        {
            return spawned;
        }

        CurrentWave++;
        var wave = _waves.Dequeue();

        StructuredLog.Info("Gameplay", nameof(WaveManager), nameof(Update), "Wave started", new
        {
            currentWave = CurrentWave,
            totalWaves = TotalWaves,
            spawns = wave.Spawns.Count,
            delayAfterWave = wave.DelayAfterWave
        });

        foreach (var spawn in wave.Spawns)
        {
            spawned.Add(_enemyFactory.Create(spawn.EnemyId, spawn.Position));
        }

        StructuredLog.Info("Gameplay", nameof(WaveManager), nameof(Update), "Wave spawn complete", new
        {
            currentWave = CurrentWave,
            spawned = spawned.Count
        });

        _countdown = wave.DelayAfterWave;
        return spawned;
    }

    public float GetCountdown() => MathHelper.Max(0f, _countdown);
}

public sealed class WaveDefinition
{
    public WaveDefinition(float delayAfterWave, IEnumerable<EnemySpawn> spawns)
    {
        DelayAfterWave = delayAfterWave;
        Spawns = new List<EnemySpawn>(spawns);
    }

    public float DelayAfterWave { get; }
    public IReadOnlyList<EnemySpawn> Spawns { get; }
}

public sealed class EnemySpawn
{
    public EnemySpawn(int enemyId, Vector2 position)
    {
        EnemyId = enemyId;
        Position = position;
    }

    public int EnemyId { get; }
    public Vector2 Position { get; }
}
