package com.joancomasfdz.performancetest;

import com.joancomasfdz.java21.events.InstrumentStatusChangedEvent;
import jakarta.inject.Inject;
import jakarta.transaction.Transactional;
import jakarta.ws.rs.Consumes;
import jakarta.ws.rs.POST;
import jakarta.ws.rs.Path;
import jakarta.ws.rs.Produces;
import jakarta.ws.rs.core.MediaType;
import org.jboss.logging.Logger;
import org.jboss.resteasy.reactive.RestResponse;

import java.time.Instant;

/**
 * REST endpoint for storing instrument status changes over HTTP: the write path the API load test measures.
 */
@Path("/instrument-status")
public class InstrumentStatusEndpoint {

    private static final Logger LOG = Logger.getLogger(InstrumentStatusEndpoint.class);

    @Inject
    InstrumentStatusRepository repository;

    /**
     * Stores one instrument.status.changed event and answers its id.
     *
     * Runs in a transaction, as Panache's persist requires (the same exception as the message handler).
     *
     * @param event the instrument.status.changed CloudEvent
     * @return 201 with the stored row's id, or 400 when deviceId, previousStatus or currentStatus is missing or empty
     */
    @POST
    @Consumes(MediaType.APPLICATION_JSON)
    @Produces(MediaType.APPLICATION_JSON)
    @Transactional
    public RestResponse<CreatedInstrumentStatus> store(InstrumentStatusChangedEvent event) {
        if (event == null || isEmpty(event.getDeviceId()) || isEmpty(event.getPreviousStatus()) || isEmpty(event.getCurrentStatus())) {
            return RestResponse.status(RestResponse.Status.BAD_REQUEST);
        }

        InstrumentStatus status = new InstrumentStatus(
                event.getDeviceId(),
                event.getPreviousStatus(),
                event.getCurrentStatus(),
                Instant.now()
        );
        repository.persist(status);
        LOG.infof("Saved instrument status to database with ID: %d", status.id);

        return RestResponse.status(RestResponse.Status.CREATED, new CreatedInstrumentStatus(status.id));
    }

    private static boolean isEmpty(String value) {
        return value == null || value.isEmpty();
    }
}
