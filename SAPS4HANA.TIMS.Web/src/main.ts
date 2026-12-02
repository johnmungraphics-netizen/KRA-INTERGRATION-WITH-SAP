// SAPS4HANA.TIMS.Web/src/main.ts
import { createApp } from 'vue'
import { createPinia } from 'pinia'
import App from './App.vue'
import router from './router'
import './assets/main.css' // Make sure to create this file
import axios from 'axios'
import './assets/main.css'

// Configure axios
axios.defaults.baseURL = 'http://localhost:5000'

// Create app instance
const app = createApp(App)

// Use plugins
app.use(createPinia())
app.use(router)

// Mount app
app.mount('#app')
