// Copyright (c) 2026 vancat (https://github.com/haseeex)
// Licensed under the Apache License, Version 2.0. See LICENSE and NOTICE in the project root.
using System;
using System.Collections.Generic;
using System.IO;
using NAudio.Wave;
using NAudio.Wave.SampleProviders;

namespace Vancat.MessageSound.Services
{
    /// <summary>短时间内多个事件触发时的音频播放策略。</summary>
    public enum PlaybackPolicy
    {
        /// <summary>默认：直接播放，与之前的声音叠加。</summary>
        Overlap = 0,

        /// <summary>队列：等前面的音频播放完毕后再播放。</summary>
        Queue = 1,

        /// <summary>中断：中断正在播放的音频，立即播放新的。</summary>
        Interrupt = 2
    }

    public static class PlaybackPolicyText
    {
        public static PlaybackPolicy Parse(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return PlaybackPolicy.Overlap;
            }

            switch (value.Trim().ToLowerInvariant())
            {
                case "queue":
                    return PlaybackPolicy.Queue;
                case "interrupt":
                    return PlaybackPolicy.Interrupt;
                case "overlap":
                case "default":
                default:
                    return PlaybackPolicy.Overlap;
            }
        }

        public static string ToSettingValue(PlaybackPolicy policy)
        {
            switch (policy)
            {
                case PlaybackPolicy.Queue:
                    return "queue";
                case PlaybackPolicy.Interrupt:
                    return "interrupt";
                default:
                    return "overlap";
            }
        }

        public static bool IsValidSettingValue(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return false;
            }

            switch (value.Trim().ToLowerInvariant())
            {
                case "overlap":
                case "default":
                case "queue":
                case "interrupt":
                    return true;
                default:
                    return false;
            }
        }
    }

    /// <summary>某一时刻的播放状态快照，供面板显示进度条与当前播放信息。</summary>
    public sealed class PlaybackSnapshot
    {
        public static readonly PlaybackSnapshot Empty = new PlaybackSnapshot(false, null, 0, 0, 0, 0);

        public PlaybackSnapshot(bool isPlaying, object tag, double positionSeconds, double durationSeconds, int queuedCount, long playbackId)
        {
            IsPlaying = isPlaying;
            Tag = tag;
            PositionSeconds = positionSeconds;
            DurationSeconds = durationSeconds;
            QueuedCount = queuedCount;
            PlaybackId = playbackId;
        }

        public bool IsPlaying { get; }

        public object Tag { get; }

        public double PositionSeconds { get; }

        public double DurationSeconds { get; }

        public double Progress => DurationSeconds > 0 ? Math.Min(1.0, Math.Max(0.0, PositionSeconds / DurationSeconds)) : 0;

        public int QueuedCount { get; }

        public long PlaybackId { get; }
    }

    /// <summary>解码后的音频样本（44100Hz / 立体声 / float）。</summary>
    public sealed class CachedSound
    {
        public CachedSound(float[] samples, WaveFormat waveFormat)
        {
            Samples = samples;
            WaveFormat = waveFormat;
        }

        public float[] Samples { get; }

        public WaveFormat WaveFormat { get; }
    }

    /// <summary>
    /// NAudio 播放引擎：自研混音器，支持叠加 / 队列 / 中断三种播放策略，并暴露当前播放进度。
    /// 输出设备在首次播放时创建并持续运行（无声音时输出静音），中断时重开设备以立刻丢弃已缓冲的旧声音。
    /// </summary>
    public sealed class SoundEngine : IDisposable
    {
        public const int SampleRate = 44100;
        private const int ChannelCount = 2;
        private const int MaxCacheEntries = 96;

        private sealed class CacheEntry
        {
            public CachedSound Sound;
            public long Length;
            public DateTime LastWriteUtc;
        }

        private sealed class ActivePlayback
        {
            public CachedSound Sound;
            public object Tag;
            public int Position;
            public long Id;
        }

        private sealed class QueuedPlayback
        {
            public CachedSound Sound;
            public object Tag;
        }

        private sealed class EngineSampleProvider : ISampleProvider
        {
            private readonly SoundEngine _engine;

            public EngineSampleProvider(SoundEngine engine, WaveFormat format)
            {
                _engine = engine;
                WaveFormat = format;
            }

            public WaveFormat WaveFormat { get; }

            public int Read(float[] buffer, int offset, int count) => _engine.ReadSamples(buffer, offset, count);
        }

        private readonly object _sync = new object();
        private readonly object _deviceSync = new object();
        private readonly WaveFormat _mixerFormat;
        private readonly VolumeSampleProvider _volumeProvider;
        private readonly List<ActivePlayback> _active = new List<ActivePlayback>();
        private readonly Queue<QueuedPlayback> _queue = new Queue<QueuedPlayback>();
        private readonly Dictionary<string, CacheEntry> _cache =
            new Dictionary<string, CacheEntry>(StringComparer.OrdinalIgnoreCase);

        private WaveOutEvent _output;
        private bool _outputPlaying;
        private bool _restartPending;
        private bool _disposed;
        private long _nextId;

        public SoundEngine()
        {
            _mixerFormat = WaveFormat.CreateIeeeFloatWaveFormat(SampleRate, ChannelCount);
            var sampleProvider = new EngineSampleProvider(this, _mixerFormat);
            _volumeProvider = new VolumeSampleProvider(sampleProvider) { Volume = 0.85f };
        }

        public void SetVolume(float volume)
        {
            if (float.IsNaN(volume))
            {
                volume = 0;
            }

            _volumeProvider.Volume = Math.Max(0f, Math.Min(1f, volume));
        }

        public CachedSound GetOrLoad(string filePath)
        {
            if (string.IsNullOrWhiteSpace(filePath))
            {
                return null;
            }

            FileInfo info;
            try
            {
                info = new FileInfo(filePath);
                if (!info.Exists)
                {
                    return null;
                }
            }
            catch
            {
                return null;
            }

            lock (_sync)
            {
                if (_cache.TryGetValue(filePath, out var entry)
                    && entry.Length == info.Length
                    && entry.LastWriteUtc == info.LastWriteTimeUtc)
                {
                    return entry.Sound;
                }
            }

            var sound = Decode(filePath);
            if (sound == null)
            {
                return null;
            }

            lock (_sync)
            {
                if (_cache.Count >= MaxCacheEntries)
                {
                    _cache.Clear();
                }

                _cache[filePath] = new CacheEntry
                {
                    Sound = sound,
                    Length = info.Length,
                    LastWriteUtc = info.LastWriteTimeUtc
                };
            }

            return sound;
        }

        /// <summary>按指定策略播放一个声音。</summary>
        public bool Play(CachedSound sound, object tag, PlaybackPolicy policy)
        {
            if (sound == null || sound.Samples == null || sound.Samples.Length == 0)
            {
                return false;
            }

            var restartDevice = policy == PlaybackPolicy.Interrupt;

            lock (_sync)
            {
                if (_disposed)
                {
                    return false;
                }

                switch (policy)
                {
                    case PlaybackPolicy.Queue:
                        if (_active.Count > 0 || _queue.Count > 0)
                        {
                            _queue.Enqueue(new QueuedPlayback { Sound = sound, Tag = tag });
                        }
                        else
                        {
                            _active.Add(new ActivePlayback { Sound = sound, Tag = tag, Id = ++_nextId });
                        }

                        break;

                    case PlaybackPolicy.Interrupt:
                        _active.Clear();
                        _queue.Clear();
                        _active.Add(new ActivePlayback { Sound = sound, Tag = tag, Id = ++_nextId });
                        break;

                    default:
                        _active.Add(new ActivePlayback { Sound = sound, Tag = tag, Id = ++_nextId });
                        break;
                }
            }

            if (restartDevice)
            {
                RestartDevice();
            }
            else
            {
                StartDevice();
            }

            return true;
        }

        public PlaybackSnapshot GetSnapshot()
        {
            lock (_sync)
            {
                if (_disposed)
                {
                    return PlaybackSnapshot.Empty;
                }

                ActivePlayback latest = null;
                for (var i = 0; i < _active.Count; i++)
                {
                    var item = _active[i];
                    if (latest == null || item.Id > latest.Id)
                    {
                        latest = item;
                    }
                }

                if (latest == null)
                {
                    return new PlaybackSnapshot(false, null, 0, 0, _queue.Count, 0);
                }

                var secondsPerSample = 1.0 / (SampleRate * ChannelCount);
                var duration = latest.Sound.Samples.Length * secondsPerSample;
                var position = Math.Min(duration, latest.Position * secondsPerSample);
                return new PlaybackSnapshot(true, latest.Tag, position, duration, _queue.Count, latest.Id);
            }
        }

        /// <summary>音频线程读取回调：按策略混合当前音频、在队列模式下无缝衔接下一段。</summary>
        private int ReadSamples(float[] buffer, int offset, int count)
        {
            // 注意：NAudio 的 SampleToWaveProvider 传入的是 WaveBuffer.FloatBuffer，
            // 那是一个“伪装”成 float[] 的 byte[]，对它的 Array.Clear 按字节数清零（只会清掉 1/4），
            // 因此必须逐元素清零，否则复用缓冲里残留的旧音频会被 += 混进来，听起来就是回声/鬼畜破音。
            for (var i = 0; i < count; i++)
            {
                buffer[offset + i] = 0f;
            }

            lock (_sync)
            {
                if (_disposed)
                {
                    return count;
                }

                var written = 0;
                while (written < count)
                {
                    if (_active.Count == 0)
                    {
                        if (_queue.Count == 0)
                        {
                            break;
                        }

                        var next = _queue.Dequeue();
                        _active.Add(new ActivePlayback { Sound = next.Sound, Tag = next.Tag, Id = ++_nextId });
                    }

                    var segment = count - written;
                    for (var i = 0; i < _active.Count; i++)
                    {
                        var remaining = _active[i].Sound.Samples.Length - _active[i].Position;
                        if (remaining < segment)
                        {
                            segment = remaining;
                        }
                    }

                    if (segment <= 0)
                    {
                        _active.RemoveAll(a => a.Position >= a.Sound.Samples.Length);
                        continue;
                    }

                    var destination = offset + written;
                    for (var i = 0; i < _active.Count; i++)
                    {
                        var item = _active[i];
                        var samples = item.Sound.Samples;
                        var position = item.Position;
                        for (var j = 0; j < segment; j++)
                        {
                            buffer[destination + j] += samples[position + j];
                        }

                        item.Position = position + segment;
                    }

                    written += segment;
                    _active.RemoveAll(a => a.Position >= a.Sound.Samples.Length);
                }
            }

            return count;
        }

        private void EnsureOutputLocked()
        {
            if (_output != null)
            {
                return;
            }

            _output = new WaveOutEvent { DesiredLatency = 120, NumberOfBuffers = 2 };
            _output.PlaybackStopped += OnPlaybackStopped;
            _output.Init(_volumeProvider);
        }

        private void StartDevice()
        {
            lock (_deviceSync)
            {
                if (_disposed || _restartPending)
                {
                    return;
                }

                try
                {
                    EnsureOutputLocked();
                    if (!_outputPlaying)
                    {
                        _output.Play();
                        _outputPlaying = true;
                    }
                }
                catch
                {
                }
            }
        }

        /// <summary>
        /// 停止并重新启动输出设备，立刻丢弃已缓冲的旧音频。
        /// 注意：WaveOutEvent.Stop() 不会等待播放线程退出，若紧接着调用 Play() 会出现两个播放线程并发读取缓冲
        /// （表现为回声 / 鬼畜破音），所以这里等 PlaybackStopped（旧线程真正退出）后再重新 Play。
        /// </summary>
        private void RestartDevice()
        {
            lock (_deviceSync)
            {
                if (_disposed)
                {
                    return;
                }

                try
                {
                    EnsureOutputLocked();
                    if (_outputPlaying)
                    {
                        _restartPending = true;
                        _outputPlaying = false;
                        _output.Stop();
                    }
                    else if (!_restartPending)
                    {
                        _output.Play();
                        _outputPlaying = true;
                    }
                }
                catch
                {
                }
            }
        }

        private void OnPlaybackStopped(object sender, StoppedEventArgs e)
        {
            lock (_deviceSync)
            {
                if (_disposed || !_restartPending)
                {
                    return;
                }

                _restartPending = false;
                try
                {
                    EnsureOutputLocked();
                    _output.Play();
                    _outputPlaying = true;
                }
                catch
                {
                    _outputPlaying = false;
                }
            }
        }

        private CachedSound Decode(string filePath)
        {
            try
            {
                using (var reader = new AudioFileReader(filePath))
                {
                    ISampleProvider provider = reader;

                    if (provider.WaveFormat.SampleRate != SampleRate)
                    {
                        provider = new WdlResamplingSampleProvider(provider, SampleRate);
                    }

                    if (provider.WaveFormat.Channels == 1)
                    {
                        provider = new MonoToStereoSampleProvider(provider);
                    }

                    if (provider.WaveFormat.Channels != ChannelCount)
                    {
                        return null;
                    }

                    var samples = new List<float>(SampleRate * 2);
                    var buffer = new float[SampleRate * ChannelCount];
                    int read;
                    while ((read = provider.Read(buffer, 0, buffer.Length)) > 0)
                    {
                        for (var i = 0; i < read; i++)
                        {
                            samples.Add(buffer[i]);
                        }
                    }

                    return new CachedSound(samples.ToArray(), _mixerFormat);
                }
            }
            catch
            {
                return null;
            }
        }

        public void Dispose()
        {
            lock (_deviceSync)
            {
                if (_disposed)
                {
                    return;
                }

                lock (_sync)
                {
                    _disposed = true;
                    _active.Clear();
                    _queue.Clear();
                }

                _restartPending = false;
                if (_output != null)
                {
                    _output.PlaybackStopped -= OnPlaybackStopped;
                }

                try
                {
                    _output?.Stop();
                }
                catch
                {
                }

                try
                {
                    _output?.Dispose();
                }
                catch
                {
                }

                _output = null;
                _outputPlaying = false;
            }
        }
    }
}