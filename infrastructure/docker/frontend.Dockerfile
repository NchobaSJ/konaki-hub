FROM node:24-bookworm-slim AS development

WORKDIR /app

RUN mkdir -p node_modules .next && chown -R node:node /app

COPY --chown=node:node frontend/package.json frontend/package-lock.json ./

USER node
RUN --mount=type=cache,id=konaki-frontend-npm,target=/home/node/.npm,uid=1000,gid=1000 npm ci --prefer-offline --no-audit --no-fund

EXPOSE 3000

ENV NODE_ENV=development
ENV NEXT_TELEMETRY_DISABLED=1

CMD ["npm", "run", "dev", "--", "--hostname", "0.0.0.0"]

FROM development AS production
ENV NODE_ENV=production
COPY --chown=node:node frontend/public ./public
COPY --chown=node:node frontend/src ./src
COPY --chown=node:node frontend/next.config.ts frontend/postcss.config.mjs frontend/tsconfig.json ./
RUN npm run build
CMD ["npm", "run", "start", "--", "--hostname", "0.0.0.0"]
