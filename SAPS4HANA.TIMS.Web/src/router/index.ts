// SAPS4HANA.TIMS.Web/src/router/index.ts
import { createRouter, createWebHistory } from 'vue-router'
import DocumentList from '@/components/DocumentList.vue'
import ConfigurationForm from '@/components/ConfigurationForm.vue'

const router = createRouter({
  history: createWebHistory(import.meta.env.BASE_URL),
  routes: [
    {
      path: '/',
      redirect: '/documents'
    },
    {
      path: '/documents',
      name: 'documents',
      component: DocumentList
    },

    {
      path: '/configuration',
      name: 'configuration',
      component: ConfigurationForm
    }
  ]
})

export default router
