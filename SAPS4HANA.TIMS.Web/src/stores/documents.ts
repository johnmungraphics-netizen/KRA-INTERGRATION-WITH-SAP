// SAPS4HANA.TIMS.Web/src/stores/documents.ts
import { defineStore } from 'pinia'
import axios from 'axios'




export const useDocumentStore = defineStore('documents', {
  state: () => ({
    documents: [],
    loading: false,
    error: null as string | null,
    systemStatus: {
      databaseConnection: false,
      deviceConnection: false,
      sapConnection: false,
      lastError: null
    }
  }),

  actions: {
    async fetchPendingDocuments() {
      try {
        this.loading = true
        this.error = null
        const response = await axios.get('http://localhost:5000/api/document/pending')
        this.documents = response.data
      } catch (error) {
        this.error = 'Failed to fetch documents'
        console.error('Error fetching documents:', error)
      } finally {
        this.loading = false
      }
    },

    async retryDocument(docNum: string) {
      try {
        this.loading = true
        this.error = null
        await axios.post(`http://localhost:5000/api/document/${docNum}/retry`)
        await this.fetchPendingDocuments()
      } catch (error) {
        this.error = 'Failed to retry document'
        console.error('Error retrying document:', error)
      } finally {
        this.loading = false
      }
    },

    async checkSystemStatus() {
      try {
        const response = await axios.get('http://localhost:5000/api/status')
        this.systemStatus = response.data
      } catch (error) {
        console.error('Error checking system status:', error)
      }
    }
  }
})
