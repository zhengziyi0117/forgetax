FROM node:22-alpine
WORKDIR /app
COPY index.js ./
ENV PORT=8787 HOST=0.0.0.0
EXPOSE 8787
HEALTHCHECK --interval=20s --timeout=3s --start-period=5s --retries=3 \
  CMD wget -qO- http://127.0.0.1:${PORT}/health | grep -q '"ok":true' || exit 1
CMD ["node", "index.js"]
