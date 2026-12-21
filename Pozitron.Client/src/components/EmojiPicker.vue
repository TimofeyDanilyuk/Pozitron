<script setup lang="ts">
import { ref, computed, onMounted } from 'vue';

interface EmojiEntry {
  unicode: string;
  label?: string;
  tags?: string[];
  group?: number;
  order?: number;
}

const RECENT_KEY = 'pozitron_recent_emojis';
const MAX_RECENT = 24;

const CATEGORIES = [
  { id: -1, icon: '🕒', label: 'Недавние' },
  { id: 0, icon: '😀', label: 'Смайлы' },
  { id: 1, icon: '👋', label: 'Люди' },
  { id: 3, icon: '🐶', label: 'Природа' },
  { id: 4, icon: '🍕', label: 'Еда' },
  { id: 5, icon: '🚀', label: 'Места' },
  { id: 6, icon: '⚽', label: 'Спорт' },
  { id: 7, icon: '💡', label: 'Вещи' },
  { id: 8, icon: '❤️', label: 'Символы' }
];

let cachedData: EmojiEntry[] | null = null;
let loadPromise: Promise<EmojiEntry[]> | null = null;

async function loadEmojis(): Promise<EmojiEntry[]> {
  if (cachedData) return cachedData;
  if (!loadPromise) {
    loadPromise = import('emojibase-data/ru/compact.json').then((mod) => {
      const list = (mod.default as EmojiEntry[])
        .filter(e => e.group !== undefined && e.unicode)
        .sort((a, b) => (a.order ?? 9999) - (b.order ?? 9999));
      cachedData = list;
      return list;
    });
  }
  return loadPromise;
}

const props = defineProps<{
  selected?: string;
}>();

const emit = defineEmits<{ select: [emoji: string] }>();

const search = ref('');
const activeGroup = ref(0);
const loading = ref(!cachedData);
const allEmojis = ref<EmojiEntry[]>(cachedData || []);
const recent = ref<string[]>([]);

const loadRecent = () => {
  try {
    const raw = JSON.parse(localStorage.getItem(RECENT_KEY) || '[]');
    if (Array.isArray(raw)) recent.value = raw.filter(x => typeof x === 'string').slice(0, MAX_RECENT);
  } catch {
    recent.value = [];
  }
};

const saveRecent = (emoji: string) => {
  const next = [emoji, ...recent.value.filter(e => e !== emoji)].slice(0, MAX_RECENT);
  recent.value = next;
  localStorage.setItem(RECENT_KEY, JSON.stringify(next));
};

onMounted(async () => {
  loadRecent();
  if (recent.value.length > 0) activeGroup.value = -1;
  if (!cachedData) {
    loading.value = true;
    try {
      allEmojis.value = await loadEmojis();
    } finally {
      loading.value = false;
    }
  }
});

const visibleItems = computed(() => {
  const q = search.value.trim().toLowerCase();
  if (q) {
    return allEmojis.value
      .filter(e =>
        e.unicode === q ||
        (e.label && e.label.toLowerCase().includes(q)) ||
        (e.tags && e.tags.some(t => t.toLowerCase().includes(q)))
      )
      .slice(0, 120)
      .map(e => ({ unicode: e.unicode, title: e.label || '' }));
  }

  if (activeGroup.value === -1) {
    return recent.value.map(u => ({ unicode: u, title: '' }));
  }

  return allEmojis.value
    .filter(e => e.group === activeGroup.value)
    .map(e => ({ unicode: e.unicode, title: e.label || '' }));
});

const currentLabel = computed(() => {
  if (search.value.trim()) return 'Результаты поиска';
  return CATEGORIES.find(c => c.id === activeGroup.value)?.label || '';
});

const onSelect = (emoji: string) => {
  saveRecent(emoji);
  emit('select', emoji);
  search.value = '';
};
</script>

<template>
  <div class="surface-sheet border border-(--border-strong) rounded-xl overflow-hidden shadow-(--shadow-float)"
       @click.stop>
    <div class="p-2 border-b border-(--border-hairline) space-y-2">
      <input
        v-model="search"
        type="text"
        placeholder="Поиск эмодзи на русском..."
        class="w-full surface-subtle border border-(--border-hairline) rounded-lg px-3 py-1.5 text-xs outline-none focus:border-(--chat-accent) select-text text-(--text-ink)"
      >
      <div v-if="!search.trim()" class="flex items-center gap-0.5 overflow-x-auto no-scrollbar">
        <button
          v-for="cat in CATEGORIES"
          :key="cat.id"
          type="button"
          :title="cat.label"
          @click="activeGroup = cat.id"
          :class="[
            'w-7 h-7 rounded-md flex items-center justify-center text-sm shrink-0 transition-colors',
            activeGroup === cat.id
              ? 'bg-(--chat-accent)/18 ring-1 ring-(--chat-accent)/40'
              : 'hover:bg-(--sheet-hover) opacity-75 hover:opacity-100'
          ]"
        >
          {{ cat.icon }}
        </button>
      </div>
    </div>

    <div class="max-h-48 min-h-28 overflow-y-auto thin-scroll p-2">
      <div v-if="loading" class="grid grid-cols-8 gap-1 p-1 animate-pulse">
        <div v-for="i in 24" :key="i" class="w-8 h-8 rounded-md bg-(--sheet-subtle)"></div>
      </div>
      <template v-else>
        <p class="text-[10px] font-bold text-(--text-muted) uppercase px-1 mb-1">{{ currentLabel }}</p>
        <div v-if="visibleItems.length === 0" class="py-6 text-center text-xs text-(--text-muted)">
          {{ search.trim() ? 'Ничего не найдено' : 'Пока нет недавних эмодзи' }}
        </div>
        <div v-else class="flex flex-wrap gap-0.5">
          <button
            v-for="item in visibleItems"
            :key="item.unicode"
            type="button"
            :title="item.title"
            @click="onSelect(item.unicode)"
            :class="[
              'w-8 h-8 flex items-center justify-center rounded-lg text-lg transition-transform active:scale-90',
              selected === item.unicode
                ? 'bg-(--chat-accent)/25 ring-1 ring-(--chat-accent)'
                : 'hover:bg-(--sheet-hover)'
            ]"
          >
            {{ item.unicode }}
          </button>
        </div>
      </template>
    </div>
  </div>
</template>
