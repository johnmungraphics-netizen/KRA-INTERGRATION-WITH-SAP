// SAPS4HANA.TIMS.Web/src/api/axios.ts
import axios from 'axios';

const api = axios.create({
  baseURL: 'http://localhost:5000',
  headers: {
    'Content-Type': 'application/json',
  },
  withCredentials: true // Important for CORS with credentials
});

// Request interceptor for API calls
api.interceptors.request.use(
  async config => {
    config.headers.set('Accept', 'application/json');
    return config;
  },
  error => {
    Promise.reject(error);
  }
);

// Response interceptor for API calls
api.interceptors.response.use(
  (response) => response,
  async (error) => {
    // const originalRequest = error.config;

    // If you need to implement token refresh or other error handling
    // this is the place to do it

    return Promise.reject(error);
  }
);

export default api;
