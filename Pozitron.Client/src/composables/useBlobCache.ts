import { ref } from 'vue';
import api from '../api';

const blobCache = new Map<string, string>();
const resolvedUrls = ref<Record<string, string>>({});
let mediaCachePromise: Promise<Cache> | null = null;

function getMediaCache(): Promise<Cache> {
  if (!mediaCachePromise) {
    mediaCachePromise = caches.open('pozitron-media-v1');
  }
  return mediaCachePromise;
}

export function useBlobCache() {
  const fetchFileAsBlob = async (url: string): Promise<string> => {
    if (blobCache.has(url)) return blobCache.get(url)!;
    try {
      const path = new URL(url).pathname.replace('/api', '');
      const cacheKey = new Request(url);
      if ('caches' in window) {
        const cache = await getMediaCache();
        const cached = await cache.match(cacheKey);
        if (cached) {
          const blob = await cached.blob();
          const blobUrl = URL.createObjectURL(blob);
          blobCache.set(url, blobUrl);
          return blobUrl;
        }
        const response = await api.get(path, { responseType: 'blob' });
        const contentType = response.headers['content-type'] || response.data.type || 'application/octet-stream';
        await cache.put(cacheKey, new Response(response.data, { headers: { 'Content-Type': contentType } }));
        const blobUrl = URL.createObjectURL(response.data);
        blobCache.set(url, blobUrl);
        return blobUrl;
      }
      const response = await api.get(path, { responseType: 'blob' });
      const blobUrl = URL.createObjectURL(response.data);
      blobCache.set(url, blobUrl);
      return blobUrl;
    } catch {
      return url;
    }
  };

  const resolveUrl = async (url: string) => {
    if (!url || resolvedUrls.value[url]) return;
    if (!url.includes('/api/files/')) {
      resolvedUrls.value[url] = url;
      return;
    }
    resolvedUrls.value[url] = await fetchFileAsBlob(url);
  };

  const getResolvedUrl = (url: string | undefined): string => {
    if (!url) return '';
    if (!url.includes('/api/files/')) return url;
    return resolvedUrls.value[url] || '';
  };

  return { fetchFileAsBlob, resolveUrl, getResolvedUrl, resolvedUrls };
}