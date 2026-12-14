import { createPinia } from 'pinia'
import { createApp } from 'vue'
import App from './App.vue'
import { installSession } from './app/setup'
import { i18n } from './i18n'
import { router } from './router'
import '@fontsource-variable/inter'
import '@fontsource-variable/source-serif-4'
import './style.css'
import { initTheme } from './theme'

initTheme()

const app = createApp(App)
app.use(createPinia())
app.use(i18n)
installSession(router)
app.use(router)
app.mount('#app')
