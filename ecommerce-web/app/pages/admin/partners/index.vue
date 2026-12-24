<template>
  <div class="space-y-4">
    <div class="admin-box flex items-center justify-between gap-3 flex-wrap">
      <div>
        <div class="text-lg font-black rtl-text">الشركاء والصلاحيات</div>
        <div class="text-sm admin-muted rtl-text">كل شريك يدخل بحسابه ويدير منتجات دولته أو قسمه فقط. الطلبات والزبائن والإعدادات تبقى للإدارة.</div>
      </div>
      <UiButton @click="openForm()">
        <Icon name="mdi:account-plus-outline" class="text-lg" />
        <span class="rtl-text">إضافة شريك</span>
      </UiButton>
    </div>

    <div v-if="error" class="admin-box text-red-500 rtl-text">{{ error }}</div>
    <div v-if="loading && !items.length" class="admin-box admin-muted rtl-text">جاري التحميل...</div>
    <div v-else-if="!items.length && !error" class="admin-box admin-muted rtl-text">ماكو شركاء بعد.</div>

    <div class="grid gap-3 xl:grid-cols-2">
      <div v-for="p in items" :key="p.id" class="admin-box" :data-partner="p.name">
        <div class="flex items-start justify-between gap-3">
          <div class="min-w-0">
            <div class="font-black rtl-text truncate">{{ p.name }}</div>
            <div class="text-sm admin-muted keep-ltr truncate">{{ [p.email, p.phone].filter(Boolean).join(' · ') }}</div>
          </div>
          <span class="badge" :class="p.isActive ? 'badge-on' : 'badge-off'">{{ p.isActive ? 'فعال' : 'موقوف' }}</span>
        </div>
        <div class="mt-3 flex flex-wrap gap-2">
          <span v-for="s in p.scopes" :key="s.marketId + (s.categoryId || '')" class="badge rtl-text">{{ s.marketName }}: {{ s.categoryId ? s.categoryName : 'كل الأقسام' }}</span>
          <span v-if="!p.scopes.length" class="badge badge-off rtl-text">بدون صلاحيات</span>
        </div>
        <div v-if="p.note" class="mt-2 text-sm admin-muted rtl-text">{{ p.note }}</div>
        <div class="mt-3 flex gap-2">
          <UiButton variant="ghost" @click="openForm(p)"><Icon name="mdi:pencil-outline" class="text-lg" /><span class="rtl-text">تعديل</span></UiButton>
          <UiButton variant="ghost" @click="remove(p)"><Icon name="mdi:trash-can-outline" class="text-lg" /><span class="rtl-text">حذف</span></UiButton>
        </div>
      </div>
    </div>

    <Teleport to="body">
      <div v-if="editing" class="fixed inset-0 z-[120] overflow-y-auto">
        <div class="fixed inset-0 bg-black/50" @click="editing = false" />
        <form class="relative mx-3 my-16 max-w-xl rounded-3xl border border-app bg-app p-4 sm:mx-auto" autocomplete="off" @submit.prevent="save">
          <div class="font-black rtl-text">{{ form.id ? 'تعديل الشريك' : 'إضافة شريك' }}</div>
          <div class="mt-4 grid gap-3">
            <label class="block"><span class="text-xs admin-muted rtl-text">اسم الشريك أو الشركة</span><input v-model="form.name" class="admin-input" required maxlength="160" /></label>
            <template v-if="!form.id">
              <label class="block"><span class="text-xs admin-muted rtl-text">الإيميل</span><input v-model="form.email" type="email" class="admin-input keep-ltr" autocomplete="off" /></label>
              <label class="block"><span class="text-xs admin-muted rtl-text">أو رقم الهاتف</span><input v-model="form.phone" class="admin-input keep-ltr" placeholder="07700000000" autocomplete="off" /></label>
            </template>
            <label class="block"><span class="text-xs admin-muted rtl-text">{{ form.id ? 'كلمة مرور جديدة (اتركها فارغة إذا ما تريد تغيرها)' : 'كلمة المرور (8 أحرف على الأقل)' }}</span><input v-model="form.password" type="password" class="admin-input keep-ltr" minlength="8" :required="!form.id" autocomplete="new-password" /></label>
            <label class="block"><span class="text-xs admin-muted rtl-text">ملاحظة (للإدارة فقط)</span><input v-model="form.note" class="admin-input" maxlength="1000" /></label>

            <div>
              <div class="text-sm font-black rtl-text">الدول والأقسام المسموحة</div>
              <div v-for="m in adminMarkets" :key="m.id" class="mt-2 rounded-2xl border border-app p-3">
                <label class="flex items-center justify-between gap-3">
                  <span class="font-bold rtl-text">{{ m.nameAr }}</span>
                  <select :value="modes[m.id] || 'none'" class="admin-input w-auto" :aria-label="`صلاحية ${m.nameAr}`" @change="setMode(m, ($event.target as HTMLSelectElement).value as Mode)">
                    <option value="none">ممنوع</option>
                    <option value="full">الدولة كاملة</option>
                    <option value="some">أقسام محددة</option>
                  </select>
                </label>
                <div v-if="modes[m.id] === 'some'" class="mt-3 flex flex-wrap gap-x-4 gap-y-2">
                  <label v-for="c in options[m.id] || []" :key="c.id" class="flex items-center gap-2 rtl-text"><input v-model="picked" type="checkbox" :value="c.id" /> {{ c.nameAr }}</label>
                  <span v-if="options[m.id] && !options[m.id]!.length" class="text-sm admin-muted rtl-text">هذه الدولة بعدها بدون أقسام.</span>
                </div>
              </div>
            </div>
            <label class="flex items-center gap-2 rtl-text"><input v-model="form.isActive" type="checkbox" /> الحساب فعال</label>
          </div>
          <div class="mt-4 flex justify-end gap-2">
            <UiButton type="button" variant="secondary" @click="editing = false"><span class="rtl-text">إلغاء</span></UiButton>
            <UiButton type="submit" :disabled="saving"><span class="rtl-text">حفظ</span></UiButton>
          </div>
        </form>
      </div>
    </Teleport>
  </div>
</template>

<script setup lang="ts">
definePageMeta({ layout: 'admin', middleware: ['admin'] })
import UiButton from '~/components/ui/UiButton.vue'
import type { AdminMarket } from '~/composables/useMarket'

type Mode = 'none' | 'full' | 'some'
type Scope = { marketId: string; categoryId: string | null; marketName?: string; categoryName?: string }
type Row = { id: string; name: string; note: string; isActive: boolean; email: string; phone: string; scopes: Scope[] }

const api = useApi()
const toast = useToast()
const { adminMarkets } = useMarket()

const items = ref<Row[]>([])
const loading = ref(false)
const saving = ref(false)
const error = ref('')
const editing = ref(false)
const form = reactive({ id: '', name: '', email: '', phone: '', password: '', note: '', isActive: true })
const modes = ref<Record<string, Mode>>({})
const picked = ref<string[]>([])
const options = ref<Record<string, Array<{ id: string; nameAr: string }>>>({})

const message = (e: any) => e?.data?.message || e?.message || 'تعذر إكمال العملية'

async function load() {
  loading.value = true
  error.value = ''
  try {
    items.value = await api.get<Row[]>('/admin/partners')
  } catch (e) {
    error.value = message(e)
  } finally {
    loading.value = false
  }
}

async function setMode(m: AdminMarket, mode: Mode) {
  modes.value[m.id] = mode
  if (mode !== 'some' || options.value[m.id]) return
  try {
    options.value[m.id] = await api.get('/admin/categories', { market: m.code, section: 'regular', rootsOnly: true })
  } catch (e) {
    toast.error(message(e))
  }
}

function openForm(p?: Row) {
  Object.assign(form, { id: p?.id || '', name: p?.name || '', email: '', phone: '', password: '', note: p?.note || '', isActive: p?.isActive ?? true })
  modes.value = {}
  options.value = {}
  picked.value = (p?.scopes || []).flatMap((s) => (s.categoryId ? [s.categoryId] : []))
  for (const m of adminMarkets.value) {
    const scopes = (p?.scopes || []).filter((s) => s.marketId === m.id)
    if (scopes.length) void setMode(m, scopes.some((s) => !s.categoryId) ? 'full' : 'some')
  }
  editing.value = true
}

async function save() {
  const scopes: Scope[] = []
  for (const m of adminMarkets.value) {
    const mode = modes.value[m.id] || 'none'
    if (mode === 'full') scopes.push({ marketId: m.id, categoryId: null })
    if (mode !== 'some') continue
    if (!options.value[m.id]) return toast.error('انتظر تحميل الأقسام ثم حاول مرة ثانية')
    const ids = options.value[m.id]!.map((c) => c.id).filter((id) => picked.value.includes(id))
    if (!ids.length) return toast.error(`اختر قسم واحد على الأقل من ${m.nameAr}`)
    scopes.push(...ids.map((categoryId) => ({ marketId: m.id, categoryId })))
  }
  const { id, ...body } = form
  saving.value = true
  try {
    if (id) await api.put(`/admin/partners/${id}`, { ...body, scopes })
    else await api.post('/admin/partners', { ...body, scopes })
    toast.success('تم الحفظ')
    form.password = ''
    editing.value = false
    await load()
  } catch (e) {
    toast.error(message(e))
  } finally {
    saving.value = false
  }
}

async function remove(p: Row) {
  if (!confirm(`حذف الشريك ${p.name}؟ منتجاته تبقى بالمتجر.`)) return
  try {
    await api.del(`/admin/partners/${p.id}`)
    toast.success('تم الحذف')
    await load()
  } catch (e) {
    toast.error(message(e))
  }
}

onMounted(load)
</script>

<style scoped>
.admin-box{ border-radius:20px; border:1px solid rgb(var(--border)); background:rgb(var(--surface)); padding:16px; }
.admin-muted{ color:rgb(var(--muted)); }
.admin-input{ width:100%; border-radius:14px; border:1px solid rgb(var(--border)); background:rgb(var(--surface-2)); padding:10px 12px; outline:none; }
.admin-input.w-auto{ width:auto; }
.badge{ padding:6px 10px; border-radius:999px; border:1px solid rgb(var(--border)); background:rgb(var(--surface-2)); font-weight:900; font-size:.8rem; }
.badge-on{ border-color:rgba(16,185,129,.35); background:rgba(16,185,129,.12); }
.badge-off{ border-color:rgba(239,68,68,.35); background:rgba(239,68,68,.12); }
</style>
