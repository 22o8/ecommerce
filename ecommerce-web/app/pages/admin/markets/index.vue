<template>
  <div class="space-y-4">
    <div class="admin-box flex items-center justify-between gap-3 flex-wrap">
      <div>
        <div class="text-lg font-black rtl-text">الدول والأسواق</div>
        <div class="text-sm admin-muted rtl-text">كل دولة إلها أقسامها ومنتجاتها وبرانداتها. الدولة المخفية ما تظهر للزبائن وتبقى تكدر تجهزها من هنا.</div>
      </div>
      <UiButton @click="openForm()">
        <Icon name="mdi:plus" class="text-lg" />
        <span class="rtl-text">إضافة دولة</span>
      </UiButton>
    </div>

    <div v-if="error" class="admin-box text-red-500 rtl-text">{{ error }}</div>
    <div v-if="loading && !items.length" class="admin-box admin-muted rtl-text">جاري التحميل...</div>

    <div class="grid gap-3 xl:grid-cols-2">
      <div v-for="m in items" :key="m.id" class="admin-box" :class="{ 'opacity-75': !m.isActive }" :data-market="m.code">
        <div class="flex items-center gap-3">
          <img v-if="m.flagUrl" :src="buildAssetUrl(m.flagUrl)" alt="" width="60" height="40" class="flag" />
          <span v-else class="flag flag--text keep-ltr">{{ m.code.toUpperCase() }}</span>
          <div class="min-w-0 flex-1">
            <div class="font-black rtl-text truncate">{{ m.nameAr }}</div>
            <div class="text-xs admin-muted keep-ltr truncate">{{ m.nameEn }} · {{ m.code }}</div>
          </div>
          <button type="button" role="switch" :aria-checked="m.isActive" :disabled="saving" class="badge" :class="m.isActive ? 'badge-on' : 'badge-off'" @click="toggle(m)">
            <Icon :name="m.isActive ? 'mdi:eye-outline' : 'mdi:eye-off-outline'" />
            {{ m.isActive ? 'ظاهرة' : 'مخفية' }}
          </button>
        </div>
        <div class="mt-3 flex flex-wrap gap-x-4 gap-y-1 text-sm admin-muted rtl-text">
          <span>{{ m.products }} منتج</span><span>{{ m.categories }} قسم</span><span>{{ m.brands }} براند</span><span>{{ m.partners }} شريك</span>
        </div>
        <div class="mt-3 flex flex-wrap gap-2">
          <UiButton variant="secondary" @click="manage(m, '/admin/products')"><span class="rtl-text">المنتجات</span></UiButton>
          <UiButton variant="secondary" @click="manage(m, '/admin/categories')"><span class="rtl-text">الأقسام</span></UiButton>
          <UiButton variant="secondary" @click="manage(m, '/admin/brands')"><span class="rtl-text">البراندات</span></UiButton>
          <UiButton variant="ghost" @click="openForm(m)"><Icon name="mdi:pencil-outline" class="text-lg" /><span class="rtl-text">تعديل</span></UiButton>
          <UiButton variant="ghost" @click="remove(m)"><Icon name="mdi:trash-can-outline" class="text-lg" /><span class="rtl-text">حذف</span></UiButton>
        </div>
      </div>
    </div>

    <Teleport to="body">
      <div v-if="editing" class="fixed inset-0 z-[120] overflow-y-auto">
        <div class="fixed inset-0 bg-black/50" @click="editing = false" />
        <form class="relative mx-3 my-16 max-w-xl rounded-3xl border border-app bg-app p-4 sm:mx-auto" @submit.prevent="save">
          <div class="font-black rtl-text">{{ form.id ? 'تعديل الدولة' : 'إضافة دولة' }}</div>
          <div class="mt-4 grid gap-3">
            <label class="block"><span class="text-xs admin-muted rtl-text">الاسم بالعربي</span><input v-model="form.nameAr" class="admin-input" required maxlength="80" placeholder="تركيا" /></label>
            <label class="block"><span class="text-xs admin-muted rtl-text">الاسم بالإنكليزي</span><input v-model="form.nameEn" class="admin-input keep-ltr" maxlength="80" placeholder="Turkey" /></label>
            <div class="grid grid-cols-2 gap-2">
              <label class="block"><span class="text-xs admin-muted rtl-text">الرمز (حروف إنكليزية، ما يتغير بعدين)</span><input v-model="form.code" class="admin-input keep-ltr" required maxlength="20" placeholder="tr" :disabled="!!form.id" /></label>
              <label class="block"><span class="text-xs admin-muted rtl-text">الترتيب</span><input v-model.number="form.sortOrder" type="number" class="admin-input keep-ltr" /></label>
            </div>
            <div>
              <span class="text-xs admin-muted rtl-text">صورة العلم</span>
              <div class="flex items-center gap-3">
                <img v-if="form.flagUrl" :src="buildAssetUrl(form.flagUrl)" alt="" width="60" height="40" class="flag" />
                <input type="file" accept="image/*" class="admin-input" :disabled="uploading" @change="uploadFlag" />
              </div>
            </div>
            <label class="flex items-center gap-2 rtl-text"><input v-model="form.isActive" type="checkbox" /> ظاهرة للزبائن</label>
          </div>
          <div class="mt-4 flex justify-end gap-2">
            <UiButton type="button" variant="secondary" @click="editing = false"><span class="rtl-text">إلغاء</span></UiButton>
            <UiButton type="submit" :disabled="saving || uploading"><span class="rtl-text">{{ uploading ? 'جاري رفع العلم...' : 'حفظ' }}</span></UiButton>
          </div>
        </form>
      </div>
    </Teleport>
  </div>
</template>

<script setup lang="ts">
definePageMeta({ layout: 'admin', middleware: ['admin'] })
import UiButton from '~/components/ui/UiButton.vue'

type Row = { id: string; code: string; nameAr: string; nameEn: string; flagUrl: string; sortOrder: number; isActive: boolean; products: number; brands: number; categories: number; partners: number }

const api = useApi()
const toast = useToast()
const { buildAssetUrl } = api
const { upload } = useDirectAdminUpload()
const market = useMarket()

const items = ref<Row[]>([])
const loading = ref(false)
const saving = ref(false)
const uploading = ref(false)
const error = ref('')
const editing = ref(false)
const form = reactive({ id: '', code: '', nameAr: '', nameEn: '', flagUrl: '', sortOrder: 0, isActive: true })

const message = (e: any) => e?.data?.message || e?.message || 'تعذر إكمال العملية'

async function load() {
  loading.value = true
  error.value = ''
  try {
    items.value = await api.get<Row[]>('/admin/markets')
  } catch (e) {
    error.value = message(e)
  } finally {
    loading.value = false
  }
}

function openForm(m?: Row) {
  Object.assign(form, m
    ? { id: m.id, code: m.code, nameAr: m.nameAr, nameEn: m.nameEn, flagUrl: m.flagUrl, sortOrder: m.sortOrder, isActive: m.isActive }
    : { id: '', code: '', nameAr: '', nameEn: '', flagUrl: '', sortOrder: Math.max(0, ...items.value.map((x) => x.sortOrder)) + 1, isActive: false })
  editing.value = true
}

/** ينفذ العملية ثم يحدّث القائمة وشريط الدول بالموقع واللوحة */
async function run(action: () => Promise<unknown>, done: string) {
  saving.value = true
  try {
    await action()
    toast.success(done)
    await Promise.all([load(), market.load(true), market.loadAdmin()])
    return true
  } catch (e) {
    toast.error(message(e))
    return false
  } finally {
    saving.value = false
  }
}

async function save() {
  const { id, ...body } = form
  if (await run(() => (id ? api.put(`/admin/markets/${id}`, body) : api.post('/admin/markets', body)), 'تم الحفظ')) editing.value = false
}

const toggle = (m: Row) =>
  run(() => api.put(`/admin/markets/${m.id}`, { nameAr: m.nameAr, nameEn: m.nameEn, flagUrl: m.flagUrl, sortOrder: m.sortOrder, isActive: !m.isActive }), m.isActive ? 'انخفت الدولة عن الزبائن' : 'صارت الدولة ظاهرة للزبائن')

function remove(m: Row) {
  if (confirm(`حذف ${m.nameAr}؟`)) return run(() => api.del(`/admin/markets/${m.id}`), 'تم الحذف')
}

async function uploadFlag(e: Event) {
  const file = (e.target as HTMLInputElement).files?.[0]
  if (!file) return
  uploading.value = true
  try {
    form.flagUrl = await upload('admin/markets/upload', file, { fallbackToBff: true })
  } catch (err) {
    toast.error(message(err))
  } finally {
    uploading.value = false
  }
}

const manage = (m: Row, path: string) => market.select(m.code, path)

onMounted(load)
</script>

<style scoped>
.admin-box{ border-radius:20px; border:1px solid rgb(var(--border)); background:rgb(var(--surface)); padding:16px; }
.admin-muted{ color:rgb(var(--muted)); }
.admin-input{ width:100%; border-radius:14px; border:1px solid rgb(var(--border)); background:rgb(var(--surface-2)); padding:10px 12px; outline:none; }
.admin-input:disabled{ opacity:.6; }
.flag{ width:60px; height:40px; flex:0 0 auto; object-fit:cover; border-radius:8px; border:1px solid rgb(var(--border)); }
.flag--text{ display:grid; place-items:center; font-weight:900; background:rgb(var(--surface-2)); }
.badge{ display:inline-flex; align-items:center; gap:6px; padding:8px 12px; border-radius:999px; border:1px solid rgb(var(--border)); font-weight:900; font-size:.85rem; }
.badge-on{ border-color:rgba(16,185,129,.35); background:rgba(16,185,129,.12); }
.badge-off{ border-color:rgba(239,68,68,.35); background:rgba(239,68,68,.12); }
</style>
