<script setup lang="ts">
import { computed } from 'vue';
import { useRoute, useRouter } from 'vue-router';
import { ArrowLeft } from '../components/icons';

const route = useRoute();
const router = useRouter();
const isPrivacy = computed(() => route.path === '/privacy');
</script>

<template>
  <div class="min-h-screen bg-[var(--canvas-bg)] text-[var(--text-ink)] overflow-y-auto px-4 py-8">
    <div class="max-w-2xl mx-auto surface-sheet rounded-xl p-6 sm:p-8 space-y-6">
      <div class="flex items-center justify-between gap-4 pb-4 border-b border-[var(--border-hairline)]">
        <button
          type="button"
          @click="router.back()"
          class="inline-flex items-center gap-2 text-xs font-medium text-[var(--text-secondary)] hover:text-[var(--text-ink)] transition-colors"
        >
          <ArrowLeft class="w-4 h-4" />
          <span>Назад</span>
        </button>
        <div class="flex items-center gap-3 text-xs">
          <router-link
            to="/terms"
            :class="!isPrivacy ? 'font-semibold text-[var(--chat-accent)]' : 'text-[var(--text-muted)] hover:text-[var(--text-ink)]'"
          >
            Оферта
          </router-link>
          <router-link
            to="/privacy"
            :class="isPrivacy ? 'font-semibold text-[var(--chat-accent)]' : 'text-[var(--text-muted)] hover:text-[var(--text-ink)]'"
          >
            Политика данных
          </router-link>
        </div>
      </div>

      <template v-if="!isPrivacy">
        <div class="space-y-2">
          <h1 class="text-xl font-semibold">Пользовательское соглашение (Оферта)</h1>
          <p class="text-xs text-[var(--text-muted)]">Сервис обмена сообщениями Pozitron</p>
        </div>

        <div class="space-y-4 text-sm text-[var(--text-secondary)] leading-relaxed">
          <section class="space-y-1.5">
            <h2 class="font-semibold text-[var(--text-ink)]">1. Общие положения</h2>
            <p>
              Настоящее соглашение регулирует порядок использования веб-приложения и PWA-клиента Pozitron.
              Регистрация аккаунта или вход в сервис означает принятие условий настоящего документа.
            </p>
          </section>

          <section class="space-y-1.5">
            <h2 class="font-semibold text-[var(--text-ink)]">2. Правила использования</h2>
            <p>
              Пользователь обязуется не распространять вредоносное ПО, спам, не предпринимать попыток
              несанкционированного доступа к серверам и учётным записям других участников.
            </p>
          </section>

          <section class="space-y-1.5">
            <h2 class="font-semibold text-[var(--text-ink)]">3. Ответственность и доступность</h2>
            <p>
              Администрация обеспечивает работоспособность сервиса в разумных пределах и оставляет за собой
              право ограничивать доступ при нарушении правил сообщества.
            </p>
          </section>
        </div>
      </template>

      <template v-else>
        <div class="space-y-2">
          <h1 class="text-xl font-semibold">Политика обработки данных</h1>
          <p class="text-xs text-[var(--text-muted)]">Сервис обмена сообщениями Pozitron</p>
        </div>

        <div class="space-y-4 text-sm text-[var(--text-secondary)] leading-relaxed">
          <section class="space-y-1.5">
            <h2 class="font-semibold text-[var(--text-ink)]">1. Какие данные хранятся</h2>
            <p>
              Сервис сохраняет только данные, необходимые для работы мессенджера: логин (никнейм),
              хэш пароля, секретный вопрос для восстановления, профиль (аватар, статус), историю
              переписки, вложения и настройки уведомлений.
            </p>
          </section>

          <section class="space-y-1.5">
            <h2 class="font-semibold text-[var(--text-ink)]">2. Цели обработки</h2>
            <p>
              Данные используются исключительно для аутентификации пользователя, доставки сообщений,
              отображения медиафайлов и защиты аккаунта от несанкционированного доступа.
            </p>
          </section>

          <section class="space-y-1.5">
            <h2 class="font-semibold text-[var(--text-ink)]">3. Передача третьим лицам и удаление</h2>
            <p>
              Персональные данные не передаются сторонним рекламным сетям и не продаются третьим лицам.
              Пользователь может удалить свои сообщения или обратиться к администратору для удаления аккаунта.
            </p>
          </section>
        </div>
      </template>
    </div>
  </div>
</template>
