import * as signalR from '@microsoft/signalr'
import { useAuthStore } from '../stores/auth'
import { getHubUrl } from '../config/env'

class SignalRService {
  private connection: signalR.HubConnection | null = null
  private startPromise: Promise<void> | null = null
  private eventHandlers: { [eventName: string]: ((...args: any[]) => void)[] } = {}

  public startConnection(): Promise<void> {
    if (this.connection && this.connection.state === signalR.HubConnectionState.Connected) {
      return Promise.resolve()
    }

    if (this.startPromise) {
      return this.startPromise
    }

    const authStore = useAuthStore()
    const token = authStore.token

    if (!token) {
      console.warn('Cannot start SignalR connection without a token.')
      return Promise.resolve()
    }

    this.connection = new signalR.HubConnectionBuilder()
      .withUrl(getHubUrl(), {
        accessTokenFactory: () => authStore.token || token
      })
      .withAutomaticReconnect()
      .build()

    this.connection.on('ReceiveNotification', (notification: any) => {
      this.triggerEvent('ReceiveNotification', notification)
    })

    this.connection.on('ReceiveMessage', (message: any) => {
      this.triggerEvent('ReceiveMessage', message)
    })

    this.connection.on('ReceiveSosAlert', (signal: any) => {
      this.triggerEvent('ReceiveSosAlert', signal)
    })

    this.connection.on('ReceiveUrgentSos', (signal: any) => {
      this.triggerEvent('ReceiveUrgentSos', signal)
    })

    this.connection.on('SosResolved', (payload: any) => {
      this.triggerEvent('SosResolved', payload)
    })

    this.connection.on('ReceiveRideLocation', (position: any) => {
      this.triggerEvent('ReceiveRideLocation', position)
    })

    this.connection.on('RideMemberStoppedTracking', (payload: any) => {
      this.triggerEvent('RideMemberStoppedTracking', payload)
    })

    this.connection.on('RideStatusChanged', (payload: any) => {
      this.triggerEvent('RideStatusChanged', payload)
    })

    this.connection.onreconnected(() => {
      this.triggerEvent('Reconnected')
    })

    this.startPromise = this.connection.start()
      .then(() => {
        console.log('SignalR connected.')
      })
      .catch((err: any) => {
        console.error('Error starting SignalR connection:', err)
      })
      .finally(() => {
        this.startPromise = null
      })

    return this.startPromise
  }

  public async ensureConnected(): Promise<boolean> {
    if (this.connection?.state === signalR.HubConnectionState.Connected) {
      return true
    }
    await this.startConnection()
    const conn = this.connection as signalR.HubConnection | null
    return conn?.state === signalR.HubConnectionState.Connected
  }

  public stopConnection() {
    if (this.connection) {
      this.connection.stop()
      this.connection = null
      this.startPromise = null
    }
  }

  // --- Chat specific methods ---
  public async joinConversation(conversationId: string) {
    if (await this.ensureConnected() && this.connection) {
      await this.connection.invoke('JoinConversation', conversationId)
    }
  }

  public async leaveConversation(conversationId: string) {
    if (this.connection?.state === signalR.HubConnectionState.Connected) {
      await this.connection.invoke('LeaveConversation', conversationId)
    }
  }

  public async sendChatMessage(conversationId: string, text: string) {
    if (this.connection?.state === signalR.HubConnectionState.Connected) {
      await this.connection.invoke('SendMessage', conversationId, text)
    }
  }

  // --- Live Ride Tracking methods ---
  public async joinRideTracking(rideId: string): Promise<any[]> {
    if (await this.ensureConnected() && this.connection) {
      const result = await this.connection.invoke('JoinRideTracking', rideId)
      return Array.isArray(result) ? result : []
    }
    return []
  }

  public async leaveRideTracking(rideId: string): Promise<void> {
    if (this.connection?.state === signalR.HubConnectionState.Connected) {
      await this.connection.invoke('LeaveRideTracking', rideId)
    }
  }

  public async sendRideLocation(
    rideId: string,
    latitude: number,
    longitude: number,
    speedKmh: number | null = null,
    heading: number | null = null,
    accuracy: number | null = null
  ): Promise<void> {
    if (this.connection?.state === signalR.HubConnectionState.Connected) {
      await this.connection.invoke('SendRideLocation', rideId, latitude, longitude, speedKmh, heading, accuracy)
    }
  }

  public onReceiveMessage(handler: (message: any) => void) {
    this.on('ReceiveMessage', handler)
  }

  public offReceiveMessage(handler: (message: any) => void) {
    this.off('ReceiveMessage', handler)
  }

  // --- Custom Event Emitter ---
  public on(eventName: string, handler: (...args: any[]) => void) {
    if (!this.eventHandlers[eventName]) {
      this.eventHandlers[eventName] = []
    }
    this.eventHandlers[eventName].push(handler)
  }

  public off(eventName: string, handler: (...args: any[]) => void) {
    if (!this.eventHandlers[eventName]) return
    this.eventHandlers[eventName] = this.eventHandlers[eventName].filter(h => h !== handler)
  }

  private triggerEvent(eventName: string, ...args: any[]) {
    if (this.eventHandlers[eventName]) {
      this.eventHandlers[eventName].forEach(handler => handler(...args))
    }
  }
}

export const signalRService = new SignalRService()
