<script setup lang="ts">
import { ref, onMounted } from 'vue'
import api from '../services/api'
import { useAuthStore } from '../stores/auth'
import { escapeHtml } from '../utils/html'
import { useToast } from 'vue-toastification'
import { friendlyApiError } from '../utils/errors'
import { Trash2 } from 'lucide-vue-next'

const props = defineProps<{
  targetType: number,
  targetId: string
}>()

const comments = ref<any[]>([])
const newComment = ref('')
const authStore = useAuthStore()
const toast = useToast()
const loading = ref(true)
const loadError = ref('')
const sending = ref(false)
const deletingId = ref<string | null>(null)

const fetchComments = async () => {
  loading.value = true
  loadError.value = ''
  try {
    const res = await api.get(`/interactions/comments/${props.targetType}/${props.targetId}`)
    comments.value = Array.isArray(res.data) ? res.data : []
  } catch (e) {
    console.error('Failed to load comments', e)
    loadError.value = friendlyApiError(e, 'Не удалось загрузить комментарии')
  } finally {
    loading.value = false
  }
}

const postComment = async () => {
  if (!newComment.value.trim() || sending.value) return
  sending.value = true
  try {
    await api.post('/interactions/comments', {
      targetId: props.targetId,
      targetType: props.targetType,
      text: newComment.value.trim()
    })
    newComment.value = ''
    await fetchComments()
  } catch (e: any) {
    console.error('Failed to post comment', e)
    toast.error(friendlyApiError(e, 'Не удалось отправить комментарий'))
  } finally {
    sending.value = false
  }
}

const deleteComment = async (comment: any) => {
  if (deletingId.value || !window.confirm('Удалить этот комментарий?')) return
  deletingId.value = comment.id
  try {
    await api.delete(`/interactions/comments/${comment.id}`)
    comments.value = comments.value.filter((c) => c.id !== comment.id)
    toast.success('Комментарий удалён')
  } catch (e: any) {
    console.error('Failed to delete comment', e)
    toast.error(friendlyApiError(e, 'Не удалось удалить комментарий'))
  } finally {
    deletingId.value = null
  }
}

const highlightMentions = (text: string) => {
  const safe = escapeHtml(text)
  return safe.replace(/@([a-zA-Z0-9_.-]+)/g, '<span class="mention">@$1</span>')
}

const isOwn = (comment: any) => authStore.isAuthenticated() && comment.userId === authStore.user?.userId

onMounted(() => {
  fetchComments()
})
</script>

<template>
  <div class="comments-section">
    <h4>Комментарии ({{ comments.length }})</h4>
    <div v-if="loading" class="comments-state"><span class="small-spinner"></span> Загрузка комментариев...</div>
    <div v-else-if="loadError" class="comments-state error">
      <span>{{ loadError }}</span>
      <button type="button" class="btn-retry" @click="fetchComments">Повторить</button>
    </div>
    <div v-else class="comments-list">
      <div v-if="comments.length === 0" class="no-comments">Пока нет комментариев. Будьте первым!</div>
      <div v-for="c in comments" :key="c.id" class="comment">
        <div class="comment-header">
          <router-link :to="'/profile/' + c.username" class="comment-author">@{{ c.username }}</router-link>
          <div class="comment-header-right">
            <span class="comment-date">{{ new Date(c.createdAt).toLocaleString('ru-RU') }}</span>
            <button
              v-if="isOwn(c)"
              type="button"
              class="comment-delete"
              title="Удалить комментарий"
              aria-label="Удалить комментарий"
              :disabled="deletingId === c.id"
              @click="deleteComment(c)"
            >
              <Trash2 v-if="deletingId !== c.id" :size="16" :stroke-width="1.85" />
              <span v-else>…</span>
            </button>
          </div>
        </div>
        <div class="comment-text" v-html="highlightMentions(c.text)"></div>
      </div>
    </div>
    <div class="comment-input-area" v-if="authStore.isAuthenticated()">
      <textarea v-model="newComment" placeholder="Написать комментарий... (можно упоминать через @username)" class="input-field" :disabled="sending"></textarea>
      <button @click="postComment" class="btn-primary mt-2" :disabled="sending || !newComment.trim()">
        {{ sending ? 'Отправка...' : 'Отправить' }}
      </button>
    </div>
    <div v-else class="guest-comment-prompt">
      <router-link :to="{ path: '/auth/login', query: { redirect: $route.fullPath } }" class="guest-login-link">
        Войдите, чтобы оставить комментарий
      </router-link>
    </div>
  </div>
</template>

<style scoped>
.comments-section {
  margin-top: 16px;
  border-top: 1px solid rgba(255, 255, 255, 0.1);
  padding-top: 16px;
}
.comments-list {
  display: flex;
  flex-direction: column;
  gap: 10px;
  margin-bottom: 14px;
}
.no-comments {
  color: var(--text-muted);
  font-size: 0.88rem;
}
.comment {
  background: var(--bg-surface-elevated, #1c222e);
  border: 1px solid rgba(255, 255, 255, 0.06);
  padding: 10px;
  border-radius: 9px;
}
.comment-header {
  display: flex;
  justify-content: space-between;
  align-items: center;
  gap: 8px;
  margin-bottom: 6px;
  font-size: 0.82rem;
}
.comment-header-right {
  display: flex;
  align-items: center;
  gap: 8px;
}
.comment-author {
  color: var(--accent-primary);
  font-weight: 700;
  text-decoration: none;
  overflow: hidden;
  text-overflow: ellipsis;
}
.comment-date {
  color: var(--text-muted);
  white-space: nowrap;
  font-size: 0.75rem;
}
.comment-delete {
  background: none;
  border: none;
  color: var(--text-muted);
  cursor: pointer;
  min-width: 40px;
  min-height: 40px;
  display: inline-flex;
  align-items: center;
  justify-content: center;
  font-size: 0.9rem;
  border-radius: 8px;
}
.comments-state {
  display: flex;
  align-items: center;
  gap: 8px;
  padding: 10px 0;
  color: var(--text-muted);
  font-size: 0.88rem;
}
.comments-state.error { color: #fda29b; flex-wrap: wrap; }
.small-spinner {
  width: 18px; height: 18px;
  border: 2px solid rgba(255,255,255,0.15);
  border-top-color: var(--accent-primary);
  border-radius: 50%;
  animation: spin 0.8s linear infinite;
}
@keyframes spin { to { transform: rotate(360deg); } }
.btn-retry {
  min-height: 40px;
  padding: 6px 12px;
  border-radius: 8px;
  border: 1px solid rgba(255,255,255,0.16);
  background: var(--bg-surface-elevated, #1c222e);
  color: #fff;
  cursor: pointer;
}
.guest-comment-prompt { padding: 10px 0; font-size: 0.88rem; }
.guest-login-link {
  display: inline-flex;
  align-items: center;
  min-height: 44px;
  color: var(--accent-primary);
  font-weight: 600;
  text-decoration: none;
}
.guest-login-link:hover { text-decoration: underline; }
.comment-delete:hover {
  color: #fda29b;
  background: rgba(217, 45, 32, 0.18);
}
.comment-text {
  font-size: 0.9rem;
  color: #e4e7ec;
  line-height: 1.45;
  overflow-wrap: anywhere;
}
:deep(.mention) {
  color: var(--accent-primary);
  font-weight: 700;
}
.input-field {
  width: 100%;
  padding: 10px;
  border-radius: 9px;
  border: 1px solid rgba(255, 255, 255, 0.14);
  background: var(--bg-surface-elevated, #1c222e);
  color: white;
  min-height: 58px;
  resize: vertical;
  font-family: var(--font-body);
}
.mt-2 { margin-top: 8px; }
.btn-primary { min-height: 44px; }
.btn-primary:disabled { opacity: 0.55; cursor: not-allowed; }
</style>
