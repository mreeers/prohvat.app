import { createRouter, createWebHistory } from 'vue-router'
import HomeView from '../views/HomeView.vue'
import { useAuthStore } from '../stores/auth'

const router = createRouter({
  history: createWebHistory(import.meta.env.BASE_URL),
  routes: [
    {
      path: '/',
      name: 'home',
      component: HomeView
      // Public: anyone can view the map with rides/spots
    },
    {
      path: '/feed',
      name: 'feed',
      component: () => import('../views/FeedView.vue')
    },
    {
      path: '/auth/login',
      name: 'login',
      component: () => import('../views/LoginView.vue')
    },
    {
      path: '/login',
      redirect: (to) => ({ path: '/auth/login', query: to.query })
    },
    {
      path: '/auth/register',
      name: 'register',
      component: () => import('../views/RegisterView.vue')
    },
    {
      path: '/auth/forgot-password',
      name: 'forgot-password',
      component: () => import('../views/ForgotPasswordView.vue')
    },
    {
      path: '/auth/reset-password',
      name: 'reset-password',
      component: () => import('../views/ResetPasswordView.vue')
    },
    {
      path: '/auth/oauth-callback',
      name: 'oauth-callback',
      component: () => import('../views/OAuthCallbackView.vue')
    },
    {
      path: '/privacy',
      name: 'privacy',
      component: () => import('../views/PrivacyView.vue')
    },
    {
      path: '/download',
      name: 'download',
      component: () => import('../views/DownloadView.vue')
    },
    {
      path: '/rides/new',
      name: 'createRide',
      component: () => import('../views/CreateRideView.vue'),
      meta: { requiresAuth: true }
    },
    {
      // My garage (private — shows only MY vehicles + add button)
      path: '/garage',
      name: 'garage',
      component: () => import('../views/GarageView.vue'),
      meta: { requiresAuth: true }
    },
    {
      // Add new vehicle (private)
      path: '/garage/new',
      name: 'new-vehicle',
      component: () => import('../views/NewVehicleView.vue'),
      meta: { requiresAuth: true }
    },
    {
      // Public vehicle / logbook view — anyone can read
      path: '/garage/:id',
      name: 'vehicle-detail',
      component: () => import('../views/VehicleDetailView.vue')
    },
    {
      path: '/tuning',
      name: 'tuning',
      component: () => import('../views/TuningView.vue')
    },
    {
      // Public profile view
      path: '/profile/:username',
      name: 'profile',
      component: () => import('../views/ProfileView.vue')
    },
    {
      path: '/friends',
      name: 'friends',
      component: () => import('../views/FriendsView.vue'),
      meta: { requiresAuth: true }
    },
    {
      path: '/map/users',
      name: 'map-users',
      component: HomeView
    },
    {
      path: '/map/spots',
      name: 'map-spots',
      component: HomeView
    },
    {
      path: '/videos',
      name: 'videos',
      component: () => import('../views/VideosView.vue')
    },
    {
      path: '/settings',
      name: 'settings',
      component: () => import('../views/SettingsView.vue'),
      meta: { requiresAuth: true }
    },
    {
      path: '/messages',
      name: 'messages',
      component: () => import('../views/MessagesView.vue'),
      meta: { requiresAuth: true }
    },
    {
      path: '/:pathMatch(.*)*',
      name: 'not-found',
      component: () => import('../views/NotFoundView.vue')
    }
  ]
})

// Navigation guard: redirect to login for protected routes
router.beforeEach((to, _from, next) => {
  if (to.meta.requiresAuth) {
    const authStore = useAuthStore()
    if (!authStore.isAuthenticated()) {
      next({ name: 'login', query: { redirect: to.fullPath } })
      return
    }
  }
  next()
})

export default router
