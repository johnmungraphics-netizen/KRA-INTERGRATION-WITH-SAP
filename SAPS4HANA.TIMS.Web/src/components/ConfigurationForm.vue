<script setup lang="ts">
import { ref, onMounted } from 'vue';
import axios from 'axios';

const apiBaseUrl = '/api';

// Define response interface to match exact backend structure
interface ConfigResponse {
  dtr: {
    ticketPath: string;
    sentPath: string;
    failPath: string;
    transactionDbPath: string;
    responseTimeoutSeconds: number;
    fiscalizationEnabled: boolean;
  };
  s4Hana: {
    baseUrl: string;
    documentsEndpoint: string;
    username: string;
    sapClient: string;
    fromDate: string;
    toDate: string;
    password: string;
  };
}

// Initialize config with empty values
const config = ref({
  DTRSettings: {
    TicketPath: '',
    SentPath: '',
    FailPath: '',
    TransactionDbPath: '',
    ResponseTimeoutSeconds: 30,
    FiscalizationEnabled: false
  },
  S4Hana: {
    BaseUrl: '',
    DocumentsEndpoint: '',
    Username: '',
    Password: '',
    SapClient: '',
    FromDate: '',
    ToDate: ''
  }
});

const loading = ref(false);
const error = ref('');
const success = ref('');
const updating = ref(false);
const passwordChanged = ref(false);

// Document types configuration
const sapConfig = ref({
  invoiceType: '',
  creditType: ''
});

// Load main configuration
const loadConfig = async () => {
  try {
    loading.value = true;
    error.value = '';
    console.log('Fetching configuration...');

    const response = await axios.get<ConfigResponse>(`${apiBaseUrl}/configuration`);
    console.log('Configuration received:', response.data);

    if (response.data) {
      // Store current password
      const currentPassword = config.value.S4Hana.Password;

      // Map the response data to match frontend structure
      config.value = {
        DTRSettings: {
          TicketPath: response.data.dtr.ticketPath,
          SentPath: response.data.dtr.sentPath,
          FailPath: response.data.dtr.failPath,
          TransactionDbPath: response.data.dtr.transactionDbPath,
          ResponseTimeoutSeconds: response.data.dtr.responseTimeoutSeconds,
          FiscalizationEnabled: response.data.dtr.fiscalizationEnabled
        },
        S4Hana: {
          BaseUrl: response.data.s4Hana.baseUrl,
          DocumentsEndpoint: response.data.s4Hana.documentsEndpoint,
          Username: response.data.s4Hana.username,
          Password: currentPassword, // Keep current password
          SapClient: response.data.s4Hana.sapClient,
          FromDate: response.data.s4Hana.fromDate,
          ToDate: response.data.s4Hana.toDate
        }
      };
    }
  } catch (err) {
    if (axios.isAxiosError(err) && err.response?.data) {
      error.value = err.response.data.error || 'Failed to load configuration';
    } else {
      error.value = 'Failed to load configuration';
    }
    console.error('Failed to load configuration:', err);
  } finally {
    loading.value = false;
  }
};

// Save configuration
const saveConfig = async () => {
  try {
    loading.value = true;
    error.value = '';
    success.value = '';

    // Transform to match backend's expected format
    const payload = {
      dtr: {
        ticketPath: config.value.DTRSettings.TicketPath,
        sentPath: config.value.DTRSettings.SentPath,
        failPath: config.value.DTRSettings.FailPath,
        transactionDbPath: config.value.DTRSettings.TransactionDbPath,
        responseTimeoutSeconds: config.value.DTRSettings.ResponseTimeoutSeconds,
        fiscalizationEnabled: config.value.DTRSettings.FiscalizationEnabled
      },
      s4Hana: {
        baseUrl: config.value.S4Hana.BaseUrl,
        documentsEndpoint: config.value.S4Hana.DocumentsEndpoint,
        username: config.value.S4Hana.Username,
        password: passwordChanged.value ? config.value.S4Hana.Password : undefined,
        sapClient: config.value.S4Hana.SapClient,
        fromDate: config.value.S4Hana.FromDate,
        toDate: config.value.S4Hana.ToDate
      }
    };

    console.log('Saving configuration:', payload);
    const response = await axios.post(`${apiBaseUrl}/configuration`, payload);
    success.value = response.data.message || 'Configuration saved successfully';
    passwordChanged.value = false;
    await loadConfig();
  } catch (err) {
    if (axios.isAxiosError(err) && err.response?.data) {
      error.value = err.response.data.error || 'Failed to save configuration';
    } else {
      error.value = 'Failed to save configuration';
    }
    console.error('Failed to save configuration:', err);
  } finally {
    loading.value = false;
  }
};

// Handle password changes
const handlePasswordChange = (event: Event) => {
  const target = event.target as HTMLInputElement;
  config.value.S4Hana.Password = target.value;
  passwordChanged.value = true;
};

// Load SAP document types configuration
const loadSapConfig = async () => {
  try {
    const response = await axios.get(`${apiBaseUrl}/configuration/doctypes`);
    console.log('Loaded SAP config:', response.data);
    if (response.data) {
      sapConfig.value = {
        invoiceType: response.data.invoice_type || '',
        creditType: response.data.credit_type || ''
      };
    }
  } catch (err) {
    console.error('Error loading SAP config:', err);
    error.value = 'Failed to load document types';
  }
};

// Update SAP document types
const updateSapConfig = async () => {
  try {
    updating.value = true;
    error.value = '';

    await axios.post(`${apiBaseUrl}/configuration/doctypes`, {
      invoice_type: sapConfig.value.invoiceType,
      credit_type: sapConfig.value.creditType
    });

    success.value = 'Document types updated successfully';
    await loadSapConfig();
  } catch (err) {
    console.error('Error updating SAP config:', err);
    error.value = 'Failed to update document types';
  } finally {
    updating.value = false;
  }
};

// Initialize on mount
onMounted(() => {
  loadConfig();
  loadSapConfig();
});
</script>
<template>
  <div class="config-form">
    <form @submit.prevent="saveConfig" class="space-y-6">
      <!-- Error Alert -->
      <div v-if="error" class="rounded-md bg-red-50 p-4">
        <div class="flex">
          <div class="ml-3">
            <h3 class="text-sm font-medium text-red-800">Error</h3>
            <div class="mt-2 text-sm text-red-700">
              <p>{{ error }}</p>
            </div>
          </div>
        </div>
      </div>

      <!-- Success Alert -->
      <div v-if="success" class="rounded-md bg-green-50 p-4">
        <div class="flex">
          <div class="ml-3">
            <h3 class="text-sm font-medium text-green-800">Success</h3>
            <div class="mt-2 text-sm text-green-700">
              <p>{{ success }}</p>
            </div>
          </div>
        </div>
      </div>

      <!-- Loading State -->
      <div v-if="loading" class="text-center py-4">
        <p class="text-gray-500">Loading...</p>
      </div>

      <!-- Form Content -->
      <div v-else class="bg-white shadow px-4 py-5 sm:rounded-lg sm:p-6">
        <!-- DTR Configuration -->
        <div class="md:grid md:grid-cols-3 md:gap-6">
          <div class="md:col-span-1">
            <h3 class="text-lg font-medium leading-6 text-gray-900">DTR Configuration</h3>
            <p class="mt-1 text-sm text-gray-500">
              Configure DTR device paths and settings
            </p>
          </div>
          <div class="mt-5 md:mt-0 md:col-span-2">
            <div class="grid grid-cols-6 gap-6">
              <div class="col-span-6">
                <label class="block text-sm font-medium text-gray-700">Ticket Path</label>
                <input v-model="config.DTRSettings.TicketPath" type="text"
                       class="mt-1 block w-full rounded-md border-gray-300 shadow-sm focus:border-indigo-500 focus:ring-indigo-500 sm:text-sm" />
              </div>

              <div class="col-span-6">
                <label class="block text-sm font-medium text-gray-700">Sent Path</label>
                <input v-model="config.DTRSettings.SentPath" type="text"
                       class="mt-1 block w-full rounded-md border-gray-300 shadow-sm focus:border-indigo-500 focus:ring-indigo-500 sm:text-sm" />
              </div>

              <div class="col-span-6">
                <label class="block text-sm font-medium text-gray-700">Fail Path</label>
                <input v-model="config.DTRSettings.FailPath" type="text"
                       class="mt-1 block w-full rounded-md border-gray-300 shadow-sm focus:border-indigo-500 focus:ring-indigo-500 sm:text-sm" />
              </div>

              <div class="col-span-6">
                <label class="block text-sm font-medium text-gray-700">Transaction DB Path</label>
                <input v-model="config.DTRSettings.TransactionDbPath" type="text"
                       class="mt-1 block w-full rounded-md border-gray-300 shadow-sm focus:border-indigo-500 focus:ring-indigo-500 sm:text-sm" />
              </div>

              <div class="col-span-6 sm:col-span-3">
                <label class="block text-sm font-medium text-gray-700">Response Timeout (seconds)</label>
                <input v-model.number="config.DTRSettings.ResponseTimeoutSeconds" type="number" min="1"
                       class="mt-1 block w-full rounded-md border-gray-300 shadow-sm focus:border-indigo-500 focus:ring-indigo-500 sm:text-sm" />
              </div>


            </div>
          </div>
        </div>

        <!-- SAP Configuration -->
        <div class="md:grid md:grid-cols-3 md:gap-6 mt-8">
          <div class="md:col-span-1">
            <h3 class="text-lg font-medium leading-6 text-gray-900">SAP Configuration</h3>
            <p class="mt-1 text-sm text-gray-500">
              Configure SAP S/4HANA connection settings
            </p>
          </div>
          <div class="mt-5 md:mt-0 md:col-span-2">
            <div class="grid grid-cols-6 gap-6">
              <div class="col-span-6">
                <label class="block text-sm font-medium text-gray-700">Base URL</label>
                <input v-model="config.S4Hana.BaseUrl" type="text"
                       class="mt-1 block w-full rounded-md border-gray-300 shadow-sm focus:border-indigo-500 focus:ring-indigo-500 sm:text-sm" />
              </div>

              <div class="col-span-6">
                <label class="block text-sm font-medium text-gray-700">Documents Endpoint</label>
                <input v-model="config.S4Hana.DocumentsEndpoint" type="text"
                       class="mt-1 block w-full rounded-md border-gray-300 shadow-sm focus:border-indigo-500 focus:ring-indigo-500 sm:text-sm" />
              </div>

              <div class="col-span-6 sm:col-span-3">
                <label class="block text-sm font-medium text-gray-700">SAP Client</label>
                <input v-model="config.S4Hana.SapClient" type="text"
                       class="mt-1 block w-full rounded-md border-gray-300 shadow-sm focus:border-indigo-500 focus:ring-indigo-500 sm:text-sm" />
              </div>

              <div class="col-span-6 sm:col-span-3">
                <label class="block text-sm font-medium text-gray-700">Username</label>
                <input v-model="config.S4Hana.Username" type="text"
                       class="mt-1 block w-full rounded-md border-gray-300 shadow-sm focus:border-indigo-500 focus:ring-indigo-500 sm:text-sm" />
              </div>

              <!-- Update the password input in the SAP Configuration section -->
    <div class="col-span-6 sm:col-span-3">
      <label class="block text-sm font-medium text-gray-700">Password</label>
      <input
        :value="config.S4Hana.Password"
        @input="handlePasswordChange"
        type="password"
        class="mt-1 block w-full rounded-md border-gray-300 shadow-sm focus:border-indigo-500 focus:ring-indigo-500 sm:text-sm"
      />
    </div>
<!--
              <div class="col-span-6 sm:col-span-3">
                <label class="block text-sm font-medium text-gray-700">From Date</label>
                <input v-model="config.S4Hana.FromDate" type="text"
                       class="mt-1 block w-full rounded-md border-gray-300 shadow-sm focus:border-indigo-500 focus:ring-indigo-500 sm:text-sm"
                       placeholder="YYYYMMDD" />
              </div>

              <div class="col-span-6 sm:col-span-3">
                <label class="block text-sm font-medium text-gray-700">To Date</label>
                <input v-model="config.S4Hana.ToDate" type="text"
                       class="mt-1 block w-full rounded-md border-gray-300 shadow-sm focus:border-indigo-500 focus:ring-indigo-500 sm:text-sm"
                       placeholder="YYYYMMDD" />
              </div>

              -->
            </div>
          </div>
        </div>

        <!-- Save Button -->
        <div class="flex justify-end mt-6">
          <button type="submit" :disabled="loading"
                  class="inline-flex items-center px-4 py-2 border border-transparent text-sm font-medium rounded-md shadow-sm text-white bg-indigo-600 hover:bg-indigo-700 focus:outline-none focus:ring-2 focus:ring-offset-2 focus:ring-indigo-500 disabled:opacity-50">
            {{ loading ? 'Saving...' : 'Save Configuration' }}
          </button>
        </div>
      </div>

      <!-- SAP Document Types Configuration -->
      <div class="bg-white shadow px-4 py-5 sm:rounded-lg sm:p-6">
        <h2 class="text-lg font-medium leading-6 text-gray-900 mb-4">SAP Document Types Configuration</h2>
        <div class="grid grid-cols-1 sm:grid-cols-2 gap-6">
          <div>
            <label class="block text-sm font-medium text-gray-700">Invoice Document Type</label>
            <input
              v-model="sapConfig.invoiceType"
              type="text"
              class="mt-1 block w-full rounded-md border-gray-300 shadow-sm focus:ring-indigo-500 focus:border-indigo-500 sm:text-sm"
              placeholder="e.g. ZG2"
            />
          </div>
          <div>
            <label class="block text-sm font-medium text-gray-700">Credit Note Document Type</label>
            <input
              v-model="sapConfig.creditType"
              type="text"
              class="mt-1 block w-full rounded-md border-gray-300 shadow-sm focus:ring-indigo-500 focus:border-indigo-500 sm:text-sm"
              placeholder="e.g. ZIFI"
            />
          </div>
        </div>
        <div class="mt-4 flex justify-end">
          <button
            @click="updateSapConfig"
            :disabled="updating"
            class="inline-flex items-center px-4 py-2 border border-transparent text-sm font-medium rounded-md shadow-sm text-white bg-indigo-600 hover:bg-indigo-700 focus:outline-none focus:ring-2 focus:ring-offset-2 focus:ring-indigo-500 disabled:opacity-50"
          >
            {{ updating ? 'Updating...' : 'Update Document Types' }}
          </button>
        </div>
      </div>
    </form>
  </div>
</template>
