export type MessageToken =
  | { type: 'text'; content: string }
  | { type: 'bold'; content: string }
  | { type: 'code'; content: string }
  | { type: 'link'; text: string; href: string }
  | { type: 'codeblock'; content: string; lang: string };

const INLINE_PATTERN = /(`[^`\n]+`)|(https?:\/\/[^\s<>"{}|\\^`[\]]+)|(\*\*[^\n*]+(?:\*[^\n*]+)*\*\*)/g;

function trimTrailingPunctuation(rawUrl: string): { url: string; trailing: string } {
  let url = rawUrl;
  let trailing = '';
  while (url.length > 0 && /[.,;:!?)]$/.test(url)) {
    const last = url[url.length - 1]!;
    if (last === ')') {
      const openCount = (url.match(/\(/g) || []).length;
      const closeCount = (url.match(/\)/g) || []).length;
      if (closeCount <= openCount) break;
    }
    trailing = last + trailing;
    url = url.slice(0, -1);
  }
  return { url, trailing };
}

function isSafeHttpUrl(candidate: string): boolean {
  try {
    const parsed = new URL(candidate);
    return parsed.protocol === 'http:' || parsed.protocol === 'https:';
  } catch {
    return false;
  }
}

function tokenizeInline(text: string): MessageToken[] {
  if (!text) return [];
  const tokens: MessageToken[] = [];
  let lastIndex = 0;

  INLINE_PATTERN.lastIndex = 0;
  let match: RegExpExecArray | null;
  while ((match = INLINE_PATTERN.exec(text)) !== null) {
    if (match.index > lastIndex) {
      tokens.push({ type: 'text', content: text.slice(lastIndex, match.index) });
    }

    if (match[1]) {
      tokens.push({ type: 'code', content: match[1].slice(1, -1) });
    } else if (match[2]) {
      const { url, trailing } = trimTrailingPunctuation(match[2]);
      if (isSafeHttpUrl(url)) {
        tokens.push({ type: 'link', text: url, href: url });
      } else {
        tokens.push({ type: 'text', content: url });
      }
      if (trailing) {
        tokens.push({ type: 'text', content: trailing });
      }
    } else if (match[3]) {
      tokens.push({ type: 'bold', content: match[3].slice(2, -2) });
    }

    lastIndex = INLINE_PATTERN.lastIndex;
  }

  if (lastIndex < text.length) {
    tokens.push({ type: 'text', content: text.slice(lastIndex) });
  }

  return tokens;
}

export function parseMessageTokens(input: string): MessageToken[] {
  if (!input) return [];
  const tokens: MessageToken[] = [];
  const codeBlockRe = /```(?:([a-zA-Z0-9_-]+)\r?\n|\r?\n)?([\s\S]*?)```/g;
  let lastIndex = 0;
  let match: RegExpExecArray | null;

  while ((match = codeBlockRe.exec(input)) !== null) {
    if (match.index > lastIndex) {
      tokens.push(...tokenizeInline(input.slice(lastIndex, match.index)));
    }
    const lang = (match[1] || '').trim();
    const content = (match[2] || '').replace(/\r?\n$/, '');
    tokens.push({ type: 'codeblock', lang, content });
    lastIndex = codeBlockRe.lastIndex;
  }

  if (lastIndex < input.length) {
    tokens.push(...tokenizeInline(input.slice(lastIndex)));
  }

  return tokens;
}
