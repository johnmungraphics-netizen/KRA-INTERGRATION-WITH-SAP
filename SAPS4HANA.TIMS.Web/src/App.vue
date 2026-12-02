// SAPS4HANA.TIMS.Web/src/App.vue
<template>
  <div class="min-h-screen bg-gray-100">
    <nav class="bg-white shadow">
      <div class="mx-auto max-w-7xl px-4 sm:px-6 lg:px-8">
        <div class="flex h-16 justify-between">
          <div class="flex">
            <div class="flex flex-shrink-0 items-center">
              <span class="text-xl font-bold">SAP S/4HANA TIMS</span>
            </div>
            <div class="ml-6 flex space-x-8">
              <router-link
                to="/documents"
                class="inline-flex items-center border-b-2 px-1 pt-1 text-sm font-medium"
                :class="[
                  $route.path === '/documents'
                    ? 'border-indigo-500 text-gray-900'
                    : 'border-transparent text-gray-500 hover:border-gray-300 hover:text-gray-700'
                ]"
              >
                Documents
              </router-link>

              <router-link
                to="/configuration"
                class="inline-flex items-center border-b-2 px-1 pt-1 text-sm font-medium"
                :class="[
                  $route.path === '/configuration'
                    ? 'border-indigo-500 text-gray-900'
                    : 'border-transparent text-gray-500 hover:border-gray-300 hover:text-gray-700'
                ]"
              >
                Configuration
              </router-link>
            </div>
          </div>
        </div>
      </div>
    </nav>

    <main class="mx-auto max-w-7xl px-4 sm:px-6 lg:px-8 py-8">
      <router-view></router-view>
    </main>
  </div>
</template>
