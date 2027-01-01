<script setup lang="ts">
import { ref, onMounted } from 'vue'
import api from '../services/api'
import { useAuthStore } from '../stores/auth'
import { escapeHtml } from '../utils/html'
import { useToast } from 'vue-toastification'

const props = defineProps<{
  targetType: number,
  targetId: string
}>()

const comments = ref<any[]>([])
const newComment = ref('')
const authStore = useAuthStore()
const toast = useToast()

const fetchComments = async () => {
  try {
    const res = await api.get(`/interactions/comments/${props.targetType}/${props.targetId}`)
    comments.value = res.data || []
  } catch (e) {
    console.error('Failed to load comments', e)
  }
}

const postComment = async () => {
  if (!newComment.value.trim()) return
  try {
    await api.post('/interactions/comments', {
      targetId: props.targetId,
      targetType: props.targetType,
      text: newComment.value
    }, {
      headers: { 'Authorization': `Bearer ${authStore.token}` }
    })
    newComment.value = ''
    await fetchComments()
  } catch (e: any) {
    toast.error(e.response?.data?.Error || 'Не удалось отправить комментарий')
  }
}

const deleteComment = async (comment: any) => {
  if (!window.confirm('Удалить этот комментарий?')) return
  try {
    await api.delete(`/interactions/comments/${comment.id}`, {
      headers: { 'Authorization': `Bearer ${authStore.token}` }
    })
    comments.value = comments.value.filter((c) => c.id !== comment.id)
    toast.success('Комментарий удалён')
  } catch (e: any) {
    toast.error(e.response?.data?.Error || 'Не удалось удалить комментарий')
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
    <div class="comments-list">
      <div v-if="comments.length === 0" class="no-comments">Пока нет комментариев.</div>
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
              @click="deleteComment(c)"
            >🗑</button>
          </div>
        </div>
        <div class="comment-text" v-html="highlightMentions(c.text)"></div>
      </div>
    </div>
    <div class="comment-input-area" v-if="authStore.isAuthenticated()">
      <textarea v-model="newComment" placeholder="Написать комментарий... (можно упоминать через @username)" class="input-field"></textarea>
      <button @click="postComment" class="btn-primary mt-2">Отправить</button>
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
  padding: 2px 4px;
  font-size: 0.85rem;
  border-radius: 5px;
}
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
</style>
