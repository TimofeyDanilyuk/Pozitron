import { createRouter, createWebHistory } from 'vue-router';
import AuthView from '../views/AuthView.vue';

const router = createRouter({
  history: createWebHistory(),
  routes: [
    { path: '/', name: 'auth', component: AuthView },
    { path: '/terms', name: 'terms', component: () => import('../views/LegalView.vue') },
    { path: '/privacy', name: 'privacy', component: () => import('../views/LegalView.vue') },
    { path: '/chat', name: 'chat', component: () => import('../views/ChatView.vue'), meta: { requiresAuth: true } },
    { path: '/join/:code', name: 'join', component: () => import('../views/ChatView.vue'), meta: { requiresAuth: true } },
    { path: '/admin', name: 'admin', component: () => import('../views/AdminView.vue'), meta: { requiresAuth: true, requiresAdmin: true } }
  ]
});

router.beforeEach((to, _from, next) => {
  const token = localStorage.getItem('token');
  const user = JSON.parse(localStorage.getItem('user') || 'null');

  if (to.meta.requiresAuth && !token) {
    if (to.name === 'join' && typeof to.params.code === 'string') {
      sessionStorage.setItem('pendingInviteCode', to.params.code);
    }
    next({ name: 'auth' });
  } else if (to.meta.requiresAdmin && user?.role !== 1) {
    next({ name: 'chat' });
  } else if (to.name === 'auth' && token) {
    next({ name: 'chat' });
  } else {
    next();
  }
});

export default router;