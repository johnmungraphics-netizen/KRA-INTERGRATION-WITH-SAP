<script setup lang="ts">
const apiBaseUrl = '/api';

import { ref, onMounted, onUnmounted, computed, watch } from 'vue';
import axios, { AxiosError } from 'axios';

// Initial state hooks
const enabled = ref(false);
const loading = ref(false);
const error = ref('');

// Pagination state
const currentPage = ref(1);
const pageSize = ref(20);
const totalPages = ref(0);
const totalCount = ref(0);

// State
const activeTab = ref<'error' | 'completed' | 'pending'>('error');
const errorDocuments = ref<ErrorDocument[]>([]);
const completedDocuments = ref<CompletedDocument[]>([]);
const pendingDocuments = ref<PendingDocument[]>([]);
const isLoading = ref(false);
const documentError = ref('');
const isRetrying = ref<string | null>(null);

// Filter state
const docNumFilter = ref('');
const docTypeFilter = ref('');

// Interfaces
interface BaseDocument {
    docNum: string;
    docType: string;
    timestamp: string;
}

interface ErrorDocument extends BaseDocument {
    errorMessage: string;
    isResolved: boolean;
    severity: number;
}

interface CompletedDocument extends BaseDocument {
    cuin: string;
    cusn: string;
    fiscalSeal: string;
    qrCodePath: string;
}

interface PendingDocument extends BaseDocument {
    customerCode: string;
    items: Array<{
        itemNo: number;
        material: string;
        description: string;
        quantity: number;
        unitPrice: number;
    }>;
}

interface ErrorResponse {
    error: string;
}

interface PaginatedResponse {
    documents: CompletedDocument[];
    totalCount: number;
    currentPage: number;
    pageSize: number;
    totalPages: number;
}

// Computed filtered documents
const filteredDocuments = computed(() => {
    const documents = activeTab.value === 'error' ? errorDocuments.value :
                     activeTab.value === 'completed' ? completedDocuments.value :
                     pendingDocuments.value;

    return documents.filter(doc => {
        const matchesDocNum = docNumFilter.value === '' ||
            doc.docNum.toLowerCase().includes(docNumFilter.value.toLowerCase());
        const matchesDocType = docTypeFilter.value === '' ||
            doc.docType.toLowerCase() === docTypeFilter.value.toLowerCase();
        return matchesDocNum && matchesDocType;
    });
});

// Show load more button computed
const showLoadMore = computed(() => {
    return activeTab.value === 'completed' &&
           currentPage.value < totalPages.value &&
           completedDocuments.value.length < totalCount.value;
});

// Fetch documents
const fetchDocuments = async () => {
    try {
        isLoading.value = true;
        documentError.value = '';

        switch (activeTab.value) {
            case 'error':
                const errorResponse = await axios.get<ErrorDocument[]>(`${apiBaseUrl}/document/errors`);
                errorDocuments.value = errorResponse.data;
                break;

            case 'completed':
                const completedResponse = await axios.get<PaginatedResponse>(
                    `${apiBaseUrl}/document/completed?page=${currentPage.value}&pageSize=${pageSize.value}`
                );

                if (currentPage.value === 1) {
                    completedDocuments.value = completedResponse.data.documents;
                } else {
                    completedDocuments.value = [
                        ...completedDocuments.value,
                        ...completedResponse.data.documents
                    ];
                }

                totalPages.value = completedResponse.data.totalPages;
                totalCount.value = completedResponse.data.totalCount;
                break;

            case 'pending':
                const pendingResponse = await axios.get<PendingDocument[]>(`${apiBaseUrl}/document/pending`);
                pendingDocuments.value = pendingResponse.data;
                break;
        }
    } catch (err) {
        const axiosError = err as AxiosError<ErrorResponse>;
        documentError.value = axiosError.response?.data?.error || 'Failed to fetch documents';
        console.error('Error fetching documents:', err);
    } finally {
        isLoading.value = false;
    }
};

// Load more documents
const loadMoreDocuments = async () => {
    if (currentPage.value < totalPages.value) {
        currentPage.value++;
        await fetchDocuments();
    }
};

// Format date helper
const formatDate = (timestamp: string) => {
    try {
        return new Date(timestamp).toLocaleString();
    } catch {
        return timestamp;
    }
};

// Get document type display name
const getDocumentType = (docType: string) => {
    switch (docType) {
        case 'IN':
            return 'Invoice';
        case 'CN':
            return 'Credit Note';
        default:
            return docType;
    }
};

// Change tab handler
const changeTab = (tab: 'error' | 'completed' | 'pending') => {
    activeTab.value = tab;
    if (tab === 'completed') {
        currentPage.value = 1;
        completedDocuments.value = [];
        totalPages.value = 0;
        totalCount.value = 0;
    }
    fetchDocuments();
};

// Watch filters
watch([docNumFilter, docTypeFilter], () => {
    if (activeTab.value === 'completed') {
        currentPage.value = 1;
        completedDocuments.value = [];
        totalPages.value = 0;
        totalCount.value = 0;
        fetchDocuments();
    }
});

// Toggle fiscalization
const toggleFiscalization = async () => {
    try {
        loading.value = true;
        error.value = '';

        const response = await axios.post(`${apiBaseUrl}/system/fiscalization/toggle`, {
            enable: !enabled.value
        });

        enabled.value = response.data.enable;
    } catch (err: unknown) {
        if (axios.isAxiosError(err)) {
            error.value = err.response?.data?.error || 'Failed to toggle fiscalization';
        } else {
            error.value = 'Failed to toggle fiscalization';
        }
        console.error('Failed to toggle fiscalization:', err);
    } finally {
        loading.value = false;
    }
};

// Retry document
const retryDocument = async (doc: ErrorDocument) => {
    try {
        isRetrying.value = doc.docNum;
        const response = await axios.delete(`${apiBaseUrl}/document/${doc.docNum}`);

        if (response.status === 200) {
            errorDocuments.value = errorDocuments.value.filter(d => d.docNum !== doc.docNum);
            documentError.value = '';
        }
    } catch (err) {
        const axiosError = err as AxiosError<ErrorResponse>;
        documentError.value = axiosError.response?.data?.error || 'Failed to retry document';
        console.error('Failed to retry document:', documentError.value);
    } finally {
        isRetrying.value = null;
    }
};

// Initialize on mount
onMounted(async () => {
    try {
        const response = await axios.get(`${apiBaseUrl}/system/fiscalization/status`);
        enabled.value = response.data.enable;
    } catch (err) {
        console.error('Failed to get fiscalization status:', err);
    }

    fetchDocuments();
    const interval = setInterval(fetchDocuments, 60000);
    onUnmounted(() => clearInterval(interval));
});
</script>

<template>
  <div class="document-list p-6 max-w-7xl mx-auto bg-white rounded-lg shadow-sm">
    <!-- Header -->
    <div class="mb-8">
      <div class="flex justify-between items-center">
        <div>
          <h1 class="text-2xl font-bold text-gray-900 mb-2">SAP S/4HANA TIMS</h1>
          <p class="text-gray-500">Document Management System</p>
        </div>
        <div class="flex items-center space-x-4">
          <div class="flex items-center">
            <button
              type="button"
              :class="[
                enabled ? 'bg-indigo-600' : 'bg-gray-200',
                'relative inline-flex h-6 w-11 flex-shrink-0 cursor-pointer rounded-full border-2 border-transparent transition-colors duration-200 ease-in-out focus:outline-none focus:ring-2 focus:ring-indigo-600 focus:ring-offset-2'
              ]"
              :disabled="loading"
              @click="toggleFiscalization"
            >
              <span
                :class="[
                  enabled ? 'translate-x-5' : 'translate-x-0',
                  'pointer-events-none relative inline-block h-5 w-5 transform rounded-full bg-white shadow ring-0 transition duration-200 ease-in-out'
                ]"
              >
                <span
                  :class="[
                    enabled
                      ? 'opacity-0 duration-100 ease-out'
                      : 'opacity-100 duration-200 ease-in',
                    'absolute inset-0 flex h-full w-full items-center justify-center transition-opacity'
                  ]"
                  aria-hidden="true"
                >
                  <svg class="h-3 w-3 text-gray-400" fill="none" viewBox="0 0 12 12">
                    <path
                      d="M4 8l2-2m0 0l2-2M6 6L4 4m2 2l2 2"
                      stroke="currentColor"
                      stroke-width="2"
                      stroke-linecap="round"
                      stroke-linejoin="round"
                    />
                  </svg>
                </span>
                <span
                  :class="[
                    enabled
                      ? 'opacity-100 duration-200 ease-in'
                      : 'opacity-0 duration-100 ease-out',
                    'absolute inset-0 flex h-full w-full items-center justify-center transition-opacity'
                  ]"
                  aria-hidden="true"
                >
                  <svg
                    class="h-3 w-3 text-indigo-600"
                    fill="currentColor"
                    viewBox="0 0 12 12"
                  >
                    <path
                      d="M3.707 5.293a1 1 0 00-1.414 1.414l1.414-1.414zM5 8l-.707.707a1 1 0 001.414 0L5 8zm4.707-3.293a1 1 0 00-1.414-1.414l1.414 1.414zm-7.414 2l2 2 1.414-1.414-2-2-1.414 1.414zm3.414 2l4-4-1.414-1.414-4 4 1.414 1.414z"
                    />
                  </svg>
                </span>
              </span>
            </button>
            <span class="ml-3 text-sm font-medium text-gray-900">
              Fiscalization {{ enabled ? 'Enabled' : 'Disabled' }}
            </span>
          </div>

          <div v-if="error" class="text-sm text-red-600">
            {{ error }}
          </div>
        </div>
      </div>
    </div>

    <!-- Tabs -->
    <div class="mb-6">
      <nav class="flex space-x-1 rounded-xl bg-gray-100 p-1">
        <button
          v-for="tab in [
            { id: 'error', name: 'Errors', icon: '⚠️' },
            { id: 'completed', name: 'Completed', icon: '✅' },
            { id: 'pending', name: 'Pending', icon: '⏳' }
          ]"
          :key="tab.id"
          @click="changeTab(tab.id as any)"
          :class="[
            'flex items-center px-4 py-2.5 text-sm font-medium rounded-lg transition-all duration-200 ease-in-out',
            activeTab === tab.id
              ? 'bg-white text-blue-600 shadow-sm'
              : 'text-gray-600 hover:text-gray-800 hover:bg-gray-50'
          ]"
        >
          <span class="mr-2">{{ tab.icon }}</span>
          {{ tab.name }}
        </button>
      </nav>
    </div>

    <!-- Filters -->
    <div class="mb-6 grid grid-cols-1 md:grid-cols-3 gap-4 bg-gray-50 p-4 rounded-lg">
      <div>
        <label for="docNum" class="block text-sm font-medium text-gray-700 mb-1">Document Number</label>
        <div class="relative">
          <input
            type="text"
            id="docNum"
            v-model="docNumFilter"
            class="block w-full pl-10 pr-3 py-2.5 border border-gray-200 rounded-lg shadow-sm focus:ring-2 focus:ring-blue-500 focus:border-transparent text-sm"
            placeholder="Search by document number..."
          />
          <div class="absolute inset-y-0 left-0 pl-3 flex items-center pointer-events-none">
            <svg class="h-5 w-5 text-gray-400" viewBox="0 0 20 20" fill="currentColor">
              <path fill-rule="evenodd" d="M8 4a4 4 0 100 8 4 4 0 000-8zM2 8a6 6 0 1110.89 3.476l4.817 4.817a1 1 0 01-1.414 1.414l-4.816-4.816A6 6 0 012 8z" clip-rule="evenodd" />
            </svg>
          </div>
        </div>
      </div>
      <div>
        <label for="docType" class="block text-sm font-medium text-gray-700 mb-1">Document Type</label>
        <select
          id="docType"
          v-model="docTypeFilter"
          class="block w-full py-2.5 pl-3 pr-10 border border-gray-200 rounded-lg shadow-sm focus:ring-2 focus:ring-blue-500 focus:border-transparent text-sm"
        >
          <option value="">All Types</option>
          <option value="IN">Invoice</option>
          <option value="CN">Credit Note</option>
        </select>
      </div>
      <div class="flex items-end">
        <button
          @click="fetchDocuments"
          :disabled="isLoading"
          class="w-full flex items-center justify-center px-4 py-2.5 border border-transparent rounded-lg shadow-sm text-sm font-medium text-white bg-blue-600 hover:bg-blue-700 focus:outline-none focus:ring-2 focus:ring-offset-2 focus:ring-blue-500 disabled:opacity-50 transition-colors duration-200"
        >
          <svg v-if="isLoading" class="animate-spin -ml-1 mr-2 h-4 w-4 text-white" xmlns="http://www.w3.org/2000/svg" fill="none" viewBox="0 0 24 24">
            <circle class="opacity-25" cx="12" cy="12" r="10" stroke="currentColor" stroke-width="4"></circle>
            <path class="opacity-75" fill="currentColor" d="M4 12a8 8 0 018-8V0C5.373 0 0 5.373 0 12h4zm2 5.291A7.962 7.962 0 014 12H0c0 3.042 1.135 5.824 3 7.938l3-2.647z"></path>
          </svg>
          <span>{{ isLoading ? 'Refreshing...' : 'Refresh' }}</span>
        </button>
      </div>
    </div>

    <!-- Error Message -->
    <div v-if="documentError" class="mb-4 p-4 bg-red-100 border border-red-400 text-red-700 rounded-md">
      {{ documentError }}
    </div>

    <!-- Document Tables -->
    <div v-if="!isLoading" class="bg-white rounded-lg shadow-sm border border-gray-200">
      <!-- Error Documents -->
      <table v-if="activeTab === 'error'" class="min-w-full divide-y divide-gray-200">
        <thead>
          <tr class="bg-gray-50">
            <th scope="col" class="px-6 py-4 text-left text-xs font-medium text-gray-500 uppercase tracking-wider">Doc Num</th>
            <th scope="col" class="px-6 py-4 text-left text-xs font-medium text-gray-500 uppercase tracking-wider">Type</th>
            <th scope="col" class="px-6 py-4 text-left text-xs font-medium text-gray-500 uppercase tracking-wider">Error</th>
            <th scope="col" class="px-6 py-4 text-left text-xs font-medium text-gray-500 uppercase tracking-wider">Time</th>
            <th scope="col" class="px-6 py-4 text-left text-xs font-medium text-gray-500 uppercase tracking-wider">Actions</th>
          </tr>
        </thead>
        <tbody class="divide-y divide-gray-200">
          <tr v-for="doc in filteredDocuments" :key="doc.docNum" class="hover:bg-gray-50 transition-colors duration-150 ease-in-out">
            <td class="px-6 py-4">
              <div class="text-sm font-medium text-gray-900">{{ doc.docNum }}</div>
            </td>
            <td class="px-6 py-4">
              <span class="px-2 inline-flex text-xs leading-5 font-semibold rounded-full"
                :class="doc.docType === 'IN' ? 'bg-green-100 text-green-800' : 'bg-blue-100 text-blue-800'">
                {{ getDocumentType(doc.docType) }}
              </span>
            </td>
            <td class="px-6 py-4">
              <div class="text-sm text-red-600">{{ (doc as ErrorDocument).errorMessage }}</div>
            </td>
            <td class="px-6 py-4">
              <div class="text-sm text-gray-500">{{ formatDate(doc.timestamp) }}</div>
            </td>
            <td class="px-6 py-4 text-right">
              <button
                @click="retryDocument(doc as ErrorDocument)"
                :disabled="isRetrying === doc.docNum"
                class="inline-flex items-center px-3 py-1.5 border border-transparent text-xs font-medium rounded-full text-blue-600 hover:text-blue-800 focus:outline-none focus:ring-2 focus:ring-offset-2 focus:ring-blue-500 disabled:opacity-50 transition-colors duration-200"
              >
                <span v-if="isRetrying === doc.docNum" class="flex items-center">
                  <svg class="animate-spin -ml-1 mr-2 h-4 w-4" xmlns="http://www.w3.org/2000/svg" fill="none" viewBox="0 0 24 24">
                    <circle class="opacity-25" cx="12" cy="12" r="10" stroke="currentColor" stroke-width="4"></circle>
                    <path class="opacity-75" fill="currentColor" d="M4 12a8 8 0 018-8V0C5.373 0 0 5.373 0 12h4zm2 5.291A7.962 7.962 0 014 12H0c0 3.042 1.135 5.824 3 7.938l3-2.647z"></path>
                  </svg>
                  Retrying...
                </span>
                <span v-else class="flex items-center">
                  <svg class="mr-1.5 h-4 w-4" fill="none" stroke="currentColor" viewBox="0 0 24 24">
                    <path stroke-linecap="round" stroke-linejoin="round" stroke-width="2" d="M4 4v5h.582m15.356 2A8.001 8.001 0 004.582 9m0 0H9m11 11v-5h-.581m0 0a8.003 8.003 0 01-15.357-2m15.357 2H15" />
                  </svg>
                  Retry
                </span>
              </button>
            </td>
          </tr>
        </tbody>
      </table>

      <!-- Completed Documents -->
      <table v-if="activeTab === 'completed'" class="min-w-full divide-y divide-gray-300">
        <thead class="bg-gray-50">
          <tr>
            <th scope="col" class="px-3 py-3.5 text-left text-sm font-semibold text-gray-900">Doc Num</th>
            <th scope="col" class="px-3 py-3.5 text-left text-sm font-semibold text-gray-900">Type</th>
            <th scope="col" class="px-3 py-3.5 text-left text-sm font-semibold text-gray-900">CUIN</th>
            <th scope="col" class="px-3 py-3.5 text-left text-sm font-semibold text-gray-900">CUSN</th>
            <th scope="col" class="px-3 py-3.5 text-left text-sm font-semibold text-gray-900">Time</th>
            <!--<th scope="col" class="px-3 py-3.5 text-left text-sm font-semibold text-gray-900">Actions</th> -->
          </tr>
        </thead>
        <tbody class="divide-y divide-gray-200 bg-white">
          <tr v-for="doc in filteredDocuments" :key="doc.docNum">
            <td class="whitespace-nowrap px-3 py-4 text-sm text-gray-500">{{ doc.docNum }}</td>
            <td class="whitespace-nowrap px-3 py-4 text-sm text-gray-500">{{ getDocumentType(doc.docType) }}</td>
            <td class="whitespace-nowrap px-3 py-4 text-sm text-gray-500">{{ (doc as CompletedDocument).cuin }}</td>
            <td class="whitespace-nowrap px-3 py-4 text-sm text-gray-500">{{ (doc as CompletedDocument).cusn }}</td>
            <td class="whitespace-nowrap px-3 py-4 text-sm text-gray-500">{{ formatDate(doc.timestamp) }}</td>
            <td class="whitespace-nowrap px-3 py-4 text-sm text-gray-500">
             <!-- <a
                v-if="(doc as CompletedDocument).qrCodePath"
                :href="(doc as CompletedDocument).qrCodePath"
                target="_blank"
                class="text-indigo-600 hover:text-indigo-900"
              >
                View QR
              </a>-->
            </td>
          </tr>
        </tbody>
      </table>

      <!-- Load More Button -->
      <div v-show="showLoadMore && !isLoading"
           class="mt-4 pb-4 flex justify-center">
        <button
          @click="loadMoreDocuments"
          :disabled="currentPage >= totalPages"
          class="inline-flex items-center px-4 py-2 border border-transparent text-sm font-medium rounded-md shadow-sm text-white bg-blue-600 hover:bg-blue-700 focus:outline-none focus:ring-2 focus:ring-offset-2 focus:ring-blue-500 disabled:opacity-50"
        >
          <span>
            Load More ({{ completedDocuments.length }} of {{ totalCount }})
          </span>
        </button>
      </div>

      <!-- Pending Documents -->
      <table v-if="activeTab === 'pending'" class="min-w-full divide-y divide-gray-300">
        <thead class="bg-gray-50">
          <tr>
            <th scope="col" class="px-3 py-3.5 text-left text-sm font-semibold text-gray-900">Doc Num</th>
            <th scope="col" class="px-3 py-3.5 text-left text-sm font-semibold text-gray-900">Type</th>
            <th scope="col" class="px-3 py-3.5 text-left text-sm font-semibold text-gray-900">Customer</th>
            <th scope="col" class="px-3 py-3.5 text-left text-sm font-semibold text-gray-900">Items</th>
            <th scope="col" class="px-3 py-3.5 text-left text-sm font-semibold text-gray-900">Status</th>
          </tr>
        </thead>
        <tbody class="divide-y divide-gray-200 bg-white">
          <tr v-for="doc in filteredDocuments" :key="doc.docNum">
            <td class="whitespace-nowrap px-3 py-4 text-sm text-gray-500">{{ doc.docNum }}</td>
            <td class="whitespace-nowrap px-3 py-4 text-sm text-gray-500">{{ getDocumentType(doc.docType) }}</td>
            <td class="whitespace-nowrap px-3 py-4 text-sm text-gray-500">{{ (doc as PendingDocument).customerCode }}</td>
            <!-- Change this part in the Pending Documents table section -->
            <td class="px-3 py-4 text-sm text-gray-500">
              <div v-if="(doc as PendingDocument).items.length > 0" class="mb-1">
                {{ (doc as PendingDocument).items[0].description }}
                ({{ (doc as PendingDocument).items[0].quantity }} @ {{ (doc as PendingDocument).items[0].unitPrice }})
                <span v-if="(doc as PendingDocument).items.length > 1" class="text-gray-400 ml-1">
                  ... {{ (doc as PendingDocument).items.length - 1 }} more item(s)
                </span>
              </div>
              <div v-else class="text-gray-400">
                No items
              </div>
            </td>
            <td class="whitespace-nowrap px-3 py-4 text-sm text-yellow-600 font-medium">Pending</td>
          </tr>
        </tbody>
      </table>

      <!-- No Documents Message -->
      <div v-if="filteredDocuments.length === 0"
           class="text-center py-4 text-gray-500">
        No documents found
      </div>
    </div>

    <!-- Loading State -->
    <div v-if="isLoading" class="text-center py-4">
      <div class="inline-flex items-center px-4 py-2 font-semibold leading-6 text-sm shadow rounded-md text-white bg-indigo-500">
        <svg class="animate-spin -ml-1 mr-3 h-5 w-5 text-white" xmlns="http://www.w3.org/2000/svg" fill="none" viewBox="0 0 24 24">
          <circle class="opacity-25" cx="12" cy="12" r="10" stroke="currentColor" stroke-width="4"></circle>
          <path class="opacity-75" fill="currentColor" d="M4 12a8 8 0 018-8V0C5.373 0 0 5.373 0 12h4zm2 5.291A7.962 7.962 0 014 12H0c0 3.042 1.135 5.824 3 7.938l3-2.647z"></path>
        </svg>
        Loading...
      </div>
    </div>
  </div>

  <!-- Footer -->
  <footer class="bg-gray-50 border-t border-gray-200 mt-8">
    <div class="max-w-7xl mx-auto py-4 px-6">
      <div class="flex justify-between items-center">
        <div class="text-sm text-gray-500">
          © {{ new Date().getFullYear() }} Leysco. All rights reserved.
        </div>
        <div class="text-sm text-gray-400">
          SAP S/4HANA TIMS v1.0.0
        </div>
      </div>
    </div>
  </footer>
</template>
