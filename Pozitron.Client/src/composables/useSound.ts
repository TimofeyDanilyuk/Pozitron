import { ref } from 'vue';

const SOUND_STORAGE_KEY = 'pozitron_sound_enabled';
const soundEnabled = ref<boolean>(localStorage.getItem(SOUND_STORAGE_KEY) !== 'false');

let audioCtx: AudioContext | null = null;

function getAudioContext(): AudioContext | null {
  if (typeof window === 'undefined') return null;
  const Ctx = window.AudioContext || (window as unknown as { webkitAudioContext?: typeof AudioContext }).webkitAudioContext;
  if (!Ctx) return null;
  if (!audioCtx) {
    audioCtx = new Ctx();
  }
  if (audioCtx.state === 'suspended') {
    audioCtx.resume().catch(() => {});
  }
  return audioCtx;
}

function playTone(ctx: AudioContext, freq: number, startTime: number, duration: number, peakGain: number) {
  const osc = ctx.createOscillator();
  const gain = ctx.createGain();
  osc.type = 'sine';
  osc.frequency.setValueAtTime(freq, startTime);

  gain.gain.setValueAtTime(0.0001, startTime);
  gain.gain.exponentialRampToValueAtTime(peakGain, startTime + 0.012);
  gain.gain.exponentialRampToValueAtTime(0.0001, startTime + duration);

  osc.connect(gain);
  gain.connect(ctx.destination);
  osc.start(startTime);
  osc.stop(startTime + duration + 0.02);
}

export function playMessageSound() {
  if (!soundEnabled.value) return;
  try {
    const ctx = getAudioContext();
    if (!ctx) return;
    const now = ctx.currentTime;
    playTone(ctx, 659.25, now, 0.09, 0.06);
    playTone(ctx, 880, now + 0.065, 0.14, 0.055);
  } catch {
    // Игнорируем ошибку, если браузер ещё не получил жест пользователя для AudioContext
  }
}

export function useSound() {
  const setSoundEnabled = (value: boolean) => {
    soundEnabled.value = value;
    localStorage.setItem(SOUND_STORAGE_KEY, value ? 'true' : 'false');
    if (value) playMessageSound();
  };

  const toggleSound = () => {
    setSoundEnabled(!soundEnabled.value);
  };

  return {
    soundEnabled,
    setSoundEnabled,
    toggleSound,
    playMessageSound
  };
}
