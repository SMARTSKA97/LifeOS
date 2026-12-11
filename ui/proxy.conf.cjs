module.exports = {
  '/api': {
    target: 'http://127.0.0.1:5151',
    secure: false,
    changeOrigin: true
  },
  '/login': {
    target: 'http://127.0.0.1:5151',
    secure: false,
    changeOrigin: true,
    bypass(req) {
      if (req.method === 'GET' && req.url === '/login') {
        return '/index.html';
      }
      if (req.method === 'GET' && req.url.startsWith('/login?')) {
        return '/index.html';
      }
    }
  },
  '/connect': {
    target: 'http://127.0.0.1:5151',
    secure: false,
    changeOrigin: true
  }
};
