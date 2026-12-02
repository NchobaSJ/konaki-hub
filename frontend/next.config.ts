import type { NextConfig } from 'next'

const nextConfig: NextConfig = {
  devIndicators: false,
  // Keep recently visited workspace routes compiled during local development.
  onDemandEntries: { maxInactiveAge: 5 * 60 * 1000, pagesBufferLength: 20 },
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
