<script setup lang="ts">
import { ref, computed } from 'vue';

const emit = defineEmits<{ select: [emoji: string] }>();

const search = ref('');

const emojiCategories = [
  { label: '😀 Смайлы', emojis: ['😀','😁','😂','🤣','😃','😄','😅','😆','😉','😊','😋','😎','😍','🥰','😘','😗','😙','😚','🙂','🤗','🤩','🤔','🤨','😐','😑','😶','🙄','😏','😣','😥','😮','🤐','😯','😪','😫','😴','😌','😛','😜','😝','🤤','😒','😓','😔','😕','🙃','🤑','😲','☹️','🙁','😖','😞','😟','😤','😢','😭','😦','😧','😨','😩','🤯','😬','😰','😱','🥵','🥶','😳','🤪','😵','🥴','😠','😡','🤬','😷','🤒','🤕','🤧','🥱'] },
  { label: '👋 Жесты', emojis: ['👋','🤚','🖐️','✋','🖖','👌','🤌','🤏','✌️','🤞','🤟','🤘','🤙','👈','👉','👆','🖕','👇','☝️','👍','👎','✊','👊','🤛','🤜','👏','🙌','👐','🤲','🤝','🙏','✍️','💅','🤳','💪','🦾'] },
  { label: '❤️ Сердца', emojis: ['❤️','🧡','💛','💚','💙','💜','🖤','🤍','🤎','💔','❣️','💕','💞','💓','💗','💖','💘','💝','💟'] },
  { label: '🐶 Животные', emojis: ['🐶','🐱','🐭','🐹','🐰','🦊','🐻','🐼','🐨','🐯','🦁','🐮','🐷','🐸','🐵','🙈','🙉','🙊','🐒','🐔','🐧','🐦','🦆','🦅','🦉','🦇','🐺','🐗','🐴','🦄','🐝','🦋','🐌','🐞','🐜','🐢','🐍','🦎','🐙','🦑','🐡','🐠','🐟','🐬','🐳','🦈','🐊','🐅','🐆','🦓','🦍','🐘','🦒','🦘','🐕','🐈','🐇','🦝','🦦','🦥','🐁','🐀','🐿️','🦔'] },
  { label: '🍕 Еда', emojis: ['🍏','🍎','🍊','🍋','🍌','🍉','🍇','🍓','🫐','🍒','🍑','🥭','🍍','🥥','🥝','🍅','🥑','🥦','🌶️','🧄','🧅','🥔','🍔','🍟','🍕','🌭','🥪','🌮','🌯','🍝','🍜','🍲','🍣','🍱','🍤','🍙','🍚','🎂','🍰','🧁','🍩','🍪','🍫','🍬','🍭','🍿','☕','🍵','🧋','🍺','🍻','🥂','🍷','🥃','🍸','🍹'] },
  { label: '⚽ Спорт', emojis: ['⚽','🏀','🏈','⚾','🎾','🏐','🏉','🎱','🏓','🏸','🥊','🥋','🎯','🏆','🥇','🥈','🥉','🏅','🎖️','🎮','🕹️','♟️','🧩'] },
  { label: '🚀 Разное', emojis: ['🚗','🚕','✈️','🚀','🌍','🏠','💡','🔥','⭐','🌟','💫','❤️‍🔥','🎉','🎊','🎁','🏆','🎯','🎲','🎨','🎬','🎤','🎧','🎵','🎶'] },
];

const filtered = computed(() => {
  if (!search.value.trim()) return emojiCategories;
  return [{ label: '🔍 Результаты', emojis: emojiCategories.flatMap(c => c.emojis) }];
});

const onSelect = (emoji: string) => {
  emit('select', emoji);
  search.value = '';
};
</script>

<template>
  <div class="surface-sheet rounded-xl overflow-hidden shadow-sm"
       @click.stop>
    <div class="p-2 border-b border-hairline">
      <input v-model="search" type="text" placeholder="Поиск эмодзи..."
             class="w-full surface-subtle border border-hairline rounded-lg px-3 py-2 text-xs outline-none focus:border-[var(--chat-accent)] select-text text-ink">
    </div>
    <div class="max-h-48 overflow-y-auto thin-scroll p-2 space-y-3">
      <div v-for="cat in filtered" :key="cat.label">
        <p class="text-[10px] font-bold text-dim uppercase px-1 mb-1">{{ cat.label }}</p>
        <div class="flex flex-wrap gap-0.5">
          <button v-for="emoji in cat.emojis" :key="emoji" @click="onSelect(emoji)"
                  class="w-9 h-9 flex items-center justify-center rounded-lg text-xl hover:bg-black/[0.06] dark:hover:bg-white/[0.08] transition-colors">
            {{ emoji }}
          </button>
        </div>
      </div>
    </div>
  </div>
</template>