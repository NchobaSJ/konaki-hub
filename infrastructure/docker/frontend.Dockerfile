FROM node:24-bookworm-slim

WORKDIR /app

RUN mkdir -p node_modules .next && chown -R node:node /app

COPY --chown=node:node frontend/package.json frontend/package-lock.json ./

USER node
RUN --mount=type=cache,id=konaki-frontend-npm,target=/home/node/.npm,uid=1000,gid=1000 npm ci --prefer-offline --no-audit --no-fund

EXPOSE 3000

ENV NODE_ENV=development
ENV NEXT_TELEMETRY_DISABLED=1

CMD ["npm", "run", "dev", "--", "--hostname", "0.0.0.0"]
