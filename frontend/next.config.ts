import type { NextConfig } from 'next'

const nextConfig: NextConfig = {
  allowedDevOrigins: ['127.0.0.1', ...(process.env.KONAKI_DEV_HOST ? [process.env.KONAKI_DEV_HOST] : [])],
  logging: { incomingRequests: { ignore: [/\/(?:verify-email|reset-password)(?:[?\/]|$)/] } },
  async headers() {
    return ['/verify-email', '/reset-password'].map(source => ({
      source,
      headers: [
        { key: 'Referrer-Policy', value: 'no-referrer' },
        { key: 'Cache-Control', value: 'no-store' },
      ],
    }))
  },
}

export default nextConfig
