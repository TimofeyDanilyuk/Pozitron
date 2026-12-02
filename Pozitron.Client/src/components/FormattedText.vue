<script setup lang="ts">
import { computed } from 'vue';
import { parseMessageTokens } from '../utils/formatMessage';

const props = defineProps<{
  text: string;
}>();

const tokens = computed(() => parseMessageTokens(props.text));
</script>

<template>
  <span class="whitespace-pre-wrap"><template v-for="(tok, idx) in tokens" :key="idx"><pre v-if="tok.type === 'codeblock'" class="font-mono text-[12px] p-2.5 my-1 rounded-lg overflow-x-auto thin-scroll border border-(--border-hairline) bg-black/6 dark:bg-black/35 whitespace-pre"><code>{{ tok.content }}</code></pre><code v-else-if="tok.type === 'code'" class="font-mono text-[12px] px-1.5 py-0.5 rounded bg-black/7 dark:bg-white/9">{{ tok.content }}</code><strong v-else-if="tok.type === 'bold'" class="font-semibold">{{ tok.content }}</strong><a v-else-if="tok.type === 'link'" :href="tok.href" target="_blank" rel="noopener noreferrer" @click.stop class="underline decoration-current/60 hover:opacity-80 break-all" style="color: var(--chat-accent)">{{ tok.text }}</a><template v-else>{{ tok.content }}</template></template></span>
</template>
