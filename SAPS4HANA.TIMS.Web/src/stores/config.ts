import { defineStore } from 'pinia';
import api from '@/api/axios';
import { AxiosError } from 'axios';

interface DTRConfig {
  TicketPath: string;
  SentPath: string;
  FailPath: string;
  TransactionDbPath: string;
  ResponseTimeoutSeconds: number;
}

interface S4HanaConfig {
  BaseUrl: string;
  DocumentsEndpoint: string;
  Username: string;
  Password?: string;
}

interface Config {
  DTR: DTRConfig;
  S4Hana: S4HanaConfig;
}

interface ApiErrorResponse {
  error: string;
}

export const useConfigStore = defineStore('config', {
  state: () => ({
    config: {
      DTR: {
        TicketPath: '',
        SentPath: '',
        FailPath: '',
        TransactionDbPath: '',
        ResponseTimeoutSeconds: 30
      },
      S4Hana: {
        BaseUrl: '',
        DocumentsEndpoint: '',
        Username: '',
        Password: ''
      }
    } as Config,
    loading: false,
    error: null as string | null,
    success: null as string | null
  }),

  actions: {
    async fetchConfig() {
      try {
        this.loading = true;
        this.error = null;
        const response = await api.get<Config>('/api/configuration');
        this.config = response.data;
      } catch (err) {
        const axiosError = err as AxiosError<ApiErrorResponse>;
        this.error = axiosError.response?.data?.error || 'Failed to load configuration';
        throw err;
      } finally {
        this.loading = false;
      }
    },

    async saveConfig() {
      try {
        this.loading = true;
        this.error = null;
        this.success = null;
        await api.post('/api/configuration', this.config);
        this.success = 'Configuration saved successfully';
      } catch (err) {
        const axiosError = err as AxiosError<ApiErrorResponse>;
        this.error = axiosError.response?.data?.error || 'Failed to save configuration';
        throw err;
      } finally {
        this.loading = false;
      }
    }
  }
});
