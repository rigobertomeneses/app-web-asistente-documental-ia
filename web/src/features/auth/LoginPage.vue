<script setup lang="ts">
import { computed, nextTick, reactive, ref } from 'vue'
import { useI18n } from 'vue-i18n'
import { useRoute, useRouter } from 'vue-router'
import { isApiError } from '../../api/errors'
import LanguageSwitch from '../../app/LanguageSwitch.vue'
import ThemeToggle from '../../app/ThemeToggle.vue'
import { AppButton, AppIcon, BrandMark } from '../../components'
import { errorMessage } from '../../i18n/errors'
import { HOME_ROUTE } from '../../router/routes'
import { safeRedirect } from '../../router/guards'
import { useAuthStore } from './store'
import { validateLogin, type LoginFields } from './validation'

const DEMO_ACCOUNTS = [
  { email: 'owner@example.com', hint: 'login.demoOwner' },
  { email: 'staff@example.com', hint: 'login.demoStaff' },
] as const

const { t } = useI18n()
const route = useRoute()
const router = useRouter()
const auth = useAuthStore()

const form = reactive<LoginFields>({ email: '', password: '' })
const touched = ref(false)
const submitting = ref(false)
/** Messages from a 422 answer, already in the request language. */
const serverFieldErrors = reactive<Partial<Record<keyof LoginFields, string>>>({})
const formError = ref<string | null>(null)
const passwordInput = ref<HTMLInputElement | null>(null)

const clientErrors = computed(() => (touched.value ? validateLogin(form) : {}))

function fieldError(field: keyof LoginFields): string | undefined {
  const rule = clientErrors.value[field]
  if (rule) return t(`validation.${rule}`)
  return serverFieldErrors[field]
}

const notice = computed(() => {
  if (formError.value) return null
  if (route.query.motivo === 'vencida' || auth.lastLogoutReason === 'expired') return t('login.expired')
  if (auth.lastLogoutReason === 'manual') return t('login.loggedOut')
  return null
})

function clearServerErrors(): void {
  formError.value = null
  delete serverFieldErrors.email
  delete serverFieldErrors.password
}

async function useDemo(email: string): Promise<void> {
  form.email = email
  clearServerErrors()
  await nextTick()
  passwordInput.value?.focus()
}

async function submit(): Promise<void> {
  touched.value = true
  clearServerErrors()
  if (Object.keys(validateLogin(form)).length > 0) return

  submitting.value = true
  try {
    await auth.login(form.email, form.password)
    await router.replace(safeRedirect(route.query.redirect) ?? { name: HOME_ROUTE })
  } catch (error) {
    form.password = ''
    touched.value = false
    if (isApiError(error) && error.code === 'validation_failed') {
      serverFieldErrors.email = error.fieldError('email')
      serverFieldErrors.password = error.fieldError('password')
      if (!serverFieldErrors.email && !serverFieldErrors.password) formError.value = errorMessage(error)
    } else {
      // invalid_credentials and the rest: translated by code, never the raw server text.
      formError.value = errorMessage(error)
    }
  } finally {
    submitting.value = false
  }
}
</script>

<template>
  <div class="ruled">
    <header class="loginbar">
      <BrandMark :size="34" />
      <span class="flex-1" />
      <ThemeToggle tone="paper" />
      <LanguageSwitch />
    </header>

    <main class="stack">
      <div class="sheet back1" aria-hidden="true">
        <div class="ln w70" />
        <div class="ln" />
        <div class="ln w80" />
        <div class="ln w60" />
      </div>
      <div class="sheet back2" aria-hidden="true">
        <div class="ln w50" />
        <div class="ln" />
        <div class="ln w90" />
        <div class="hl">no es sin cargo: cuesta ARS 45.000</div>
        <div class="ln w70" />
      </div>

      <section class="sheet front" aria-labelledby="login-title">
        <div class="fold" aria-hidden="true" />
        <p class="kicker">{{ t('login.kicker') }}</p>
        <i18n-t id="login-title" keypath="login.headline" tag="h1" class="headline" scope="global">
          <template #highlight>
            <span class="hlword">{{ t('login.headlineHighlight') }}</span>
          </template>
        </i18n-t>
        <p class="lead">{{ t('login.lead') }}</p>

        <p v-if="notice" class="notice" role="status">
          <AppIcon name="clock" :size="16" />{{ notice }}
        </p>

        <form novalidate @submit.prevent="submit">
          <label class="lab" for="login-email">{{ t('login.email') }}</label>
          <div class="field" :class="{ invalid: fieldError('email') }">
            <AppIcon name="mail" :size="17" />
            <input
              id="login-email"
              v-model="form.email"
              type="email"
              name="email"
              autocomplete="username"
              inputmode="email"
              :placeholder="t('login.emailPlaceholder')"
              :aria-invalid="fieldError('email') ? 'true' : undefined"
              :aria-describedby="fieldError('email') ? 'login-email-error' : undefined"
            />
          </div>
          <p v-if="fieldError('email')" id="login-email-error" class="field-error">{{ fieldError('email') }}</p>

          <label class="lab" for="login-password">{{ t('login.passwordLabel') }}</label>
          <div class="field" :class="{ invalid: fieldError('password') }">
            <AppIcon name="lock" :size="17" />
            <input
              id="login-password"
              ref="passwordInput"
              v-model="form.password"
              type="password"
              name="password"
              autocomplete="current-password"
              :aria-invalid="fieldError('password') ? 'true' : undefined"
              :aria-describedby="fieldError('password') ? 'login-password-error' : undefined"
            />
          </div>
          <p v-if="fieldError('password')" id="login-password-error" class="field-error">{{ fieldError('password') }}</p>

          <p v-if="formError" class="form-error" role="alert">
            <AppIcon name="warning" :size="16" />{{ formError }}
          </p>

          <AppButton type="submit" variant="primary" size="lg" block icon-right="arrowRight" :loading="submitting" class="mt-2">
            {{ submitting ? t('login.submitting') : t('login.submit') }}
          </AppButton>
        </form>

        <div class="demo">
          <b>{{ t('login.demoTitle') }}</b>
          <template v-for="account in DEMO_ACCOUNTS" :key="account.email">
            ·
            <button type="button" class="demo-account" :title="t('login.demoUse', { email: account.email })" @click="useDemo(account.email)">
              {{ account.email }}
            </button>
            {{ t(account.hint) }}
          </template>
          {{ t('login.demoPassword') }}
        </div>
      </section>
    </main>

    <footer class="loginfoot">{{ t('login.footer') }}</footer>
  </div>
</template>

<style scoped>
.ruled {
  position: relative;
  min-height: 100dvh;
  overflow: hidden;
  background-color: var(--bg);
  background-image: repeating-linear-gradient(to bottom, transparent 0 31px, var(--paper-line) 31px 32px);
}
.ruled::before {
  content: '';
  position: absolute;
  top: 0;
  bottom: 0;
  left: 120px;
  width: 2px;
  background: var(--paper-margin);
}
.loginbar {
  position: absolute;
  top: 28px;
  left: 160px;
  right: 60px;
  display: flex;
  align-items: center;
  gap: 8px;
}
.stack {
  position: relative;
  width: 500px;
  max-width: calc(100% - 32px);
  margin: 0 auto;
  padding: 104px 0 96px;
}
.sheet {
  position: absolute;
  width: 500px;
  max-width: 100%;
  background: var(--paper);
  border: 1px solid var(--paper-line);
  border-radius: 4px;
  padding: 28px 34px;
  box-shadow: var(--paper-shadow);
}
.sheet.back1 {
  top: 104px;
  height: 560px;
  opacity: 0.85;
  transform: rotate(-6deg) translate(-150px, 50px);
}
.sheet.back2 {
  top: 104px;
  height: 560px;
  transform: rotate(4.5deg) translate(160px, 30px);
}
.ln {
  height: 9px;
  margin: 0 0 14px;
  border-radius: 4px;
  background: var(--paper-ghost);
}
.w50 { width: 50%; }
.w60 { width: 60%; }
.w70 { width: 70%; }
.w80 { width: 80%; }
.w90 { width: 90%; }
.hl {
  display: inline-block;
  margin: 4px 0 14px;
  padding: 2px 4px;
  border-bottom: 2px solid var(--mark);
  background: var(--mark-soft);
  color: var(--text);
  font: 500 14px var(--font-serif);
}
.sheet.front {
  position: relative;
  padding: 40px 44px 32px;
}
.fold {
  position: absolute;
  top: -1px;
  right: -1px;
  width: 44px;
  height: 44px;
  border-bottom-left-radius: 6px;
  background: linear-gradient(225deg, var(--bg) 50%, var(--paper-fold) 50%);
}
.kicker {
  color: var(--primary);
  font: 700 11.5px var(--font-sans);
  letter-spacing: 0.14em;
  text-transform: uppercase;
}
.headline {
  margin-top: 6px;
  font-size: 34px;
  line-height: 1.15;
}
.hlword {
  padding: 0 2px;
  background: linear-gradient(transparent 55%, var(--mark) 55%);
}
.dark .hlword {
  background: linear-gradient(transparent 55%, rgba(242, 196, 67, 0.45) 55%);
}
.lead {
  margin: 10px 0 26px;
  color: var(--faint);
  font-size: 14.5px;
}
.notice,
.form-error {
  display: flex;
  align-items: flex-start;
  gap: 8px;
  padding: 10px 12px;
  border-radius: 6px;
  font-size: 13px;
}
.notice {
  margin: -8px 0 6px;
  border-left: 3px solid var(--warn);
  background: var(--warn-soft);
  color: var(--text);
}
.form-error {
  margin-top: 14px;
  border-left: 3px solid var(--bad);
  background: var(--bad-soft);
  color: var(--bad);
  font-weight: 500;
}
.notice :deep(svg),
.form-error :deep(svg) {
  margin-top: 1px;
}
.lab {
  display: block;
  margin: 14px 0 6px;
  font-size: 13px;
  font-weight: 600;
}
.field {
  display: flex;
  align-items: center;
  gap: 10px;
  height: 44px;
  padding: 0 14px;
  border: 1px solid var(--border);
  border-radius: 8px;
  background: var(--surface-2);
  color: var(--faint);
  font-size: 14.5px;
}
.field:focus-within {
  border-color: var(--primary);
  box-shadow: 0 0 0 3px var(--primary-soft);
}
.field.invalid {
  border-color: var(--bad);
}
.field input {
  flex: 1;
  min-width: 0;
  height: 100%;
  background: transparent;
  color: var(--text);
  outline: none;
}
.field input::placeholder {
  color: var(--faint);
}
.field-error {
  margin-top: 6px;
  color: var(--bad);
  font-size: 12.5px;
}
.demo {
  margin-top: 18px;
  padding-top: 14px;
  border-top: 1px dashed var(--border);
  color: var(--muted);
  font-size: 12.5px;
  line-height: 1.5;
}
.demo-account {
  color: var(--primary);
  text-decoration: underline dotted;
  text-underline-offset: 3px;
}
.demo-account:hover {
  text-decoration-style: solid;
}
.loginfoot {
  position: absolute;
  bottom: 26px;
  left: 160px;
  right: 24px;
  color: var(--faint);
  font-size: 12px;
}
@media (max-width: 960px) {
  .sheet.back1,
  .sheet.back2 {
    display: none;
  }
}
@media (max-width: 640px) {
  .ruled::before {
    left: 20px;
  }
  .loginbar {
    left: 36px;
    right: 16px;
  }
  .loginfoot {
    left: 36px;
  }
  .sheet.front {
    padding: 32px 24px 24px;
  }
  .headline {
    font-size: 28px;
  }
}
</style>
